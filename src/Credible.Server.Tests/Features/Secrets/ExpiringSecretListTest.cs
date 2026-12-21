using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// The list of expired and expiring values, which the home page shows as what needs attention.
/// </summary>
public class ExpiringSecretListTest : SecretExpirationTestBase
{
    private readonly Guid _clientUid = Guid.NewGuid();

    private ExpiringSecretList.Handler List => ServiceProvider.GetRequiredService<ExpiringSecretList.Handler>();

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        // the window the expiry notifications and the Secrets list use
        services.Configure<SecretsOptions>(o => o.ExpiryWarningDays = 7);
    }

    [Test]
    public async Task List_ExpiredAndWithinTheWarningWindow_NotLater()
    {
        await CreateAsync("a", InDays(-1), name: "Expired");
        await CreateAsync("b", InDays(6), name: "Soon");
        await CreateAsync("c", InDays(8), name: "Later");
        await CreateAsync("d", null, name: "Never");

        var items = (await List.HandleAsync()).Items;

        await Assert.That(items.Select(i => i.Path)).IsEquivalentTo(["Apps/Expired", "Apps/Soon"]);
        await Assert.That(items[0].Expiry.IsExpired).IsTrue();
        await Assert.That(items[0].Expiry.IsExpiring).IsFalse();
        await Assert.That(items[1].Expiry.IsExpired).IsFalse();
        await Assert.That(items[1].Expiry.IsExpiring).IsTrue();
        await Assert.That(items[1].Kind).IsEqualTo(SecretKind.Value);
        await Assert.That(items[1].FolderUid).IsEqualTo(FolderUid);
    }

    [Test]
    public async Task List_Overrides_OnlyOfTheEnvironmentsTheCallerMayRead()
    {
        UseAdminUser();
        var production = (
            await ServiceProvider
                .GetRequiredService<CreateEnvironment.Handler>()
                .HandleAsync(new CreateEnvironmentRequest("production", null, 2))
        ).Uid;
        await ServiceProvider
            .GetRequiredService<CreateSecret.Handler>()
            .HandleAsync(
                new CreateSecretRequest(
                    FolderUid,
                    "Db",
                    "default",
                    [
                        new SecretValueOverride(Staging, "s", InDays(-2)),
                        new SecretValueOverride(production, "p", InDays(2)),
                    ]
                )
                {
                    ExpiresAt = InDays(3),
                }
            );

        var all = (await List.HandleAsync()).Items;
        await Assert.That(all.Select(i => i.Environment)).IsEquivalentTo(["staging", "production", (string?)null]);

        // read on staging only: its override and the default value
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    FolderUid,
                    [new PermissionUpdateItem(null, _clientUid, PermissionType.Client, PermissionLevel.Read, [Staging])]
                )
            );
        UseClient(_clientUid);

        var limited = (await List.HandleAsync()).Items;
        await Assert.That(limited.Select(i => i.Environment)).IsEquivalentTo(["staging", (string?)null]);
    }

    [Test]
    public async Task List_OnlyTheFoldersTheCallerMayRead()
    {
        await CreateAsync("a", InDays(1), name: "Apps");
        var other = await ServiceProvider
            .GetRequiredService<CreateFolder.Handler>()
            .HandleAsync(new CreateFolderRequest("Other", null, null));
        await ServiceProvider
            .GetRequiredService<CreateSecret.Handler>()
            .HandleAsync(new CreateSecretRequest(other.Uid, "Db", "x") { ExpiresAt = InDays(1) });

        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    FolderUid,
                    [new PermissionUpdateItem(null, _clientUid, PermissionType.Client, PermissionLevel.Read, [])]
                )
            );
        UseClient(_clientUid);

        var items = (await List.HandleAsync()).Items;
        await Assert.That(items.Select(i => i.Path)).IsEquivalentTo(["Apps/Apps"]);
    }
}
