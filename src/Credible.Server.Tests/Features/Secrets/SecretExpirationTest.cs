using Credible.Server.Authentication;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Secrets;
using Credible.Server.Features.Transforms;
using Credible.Server.Jobs;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Credible.Transforms.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// The setup and helpers of the expiration tests.
/// </summary>
public abstract class SecretExpirationTestBase : FeatureTest
{
    protected Guid FolderUid;
    protected Guid Staging;

    // the creator of a folder gets Write on it
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write), new(PermissionArea.Environments, PermissionLevel.Write)];

    protected GetSecretValue.Handler GetValue => ServiceProvider.GetRequiredService<GetSecretValue.Handler>();

    protected static DateTimeOffset InDays(double days) => DateTimeOffset.UtcNow.AddDays(days);

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTransforms();
        // below a path, as behind a reverse proxy: the links in the expiry mails keep it
        services.Configure<AuthenticationOptions>(o => o.Authority = "https://credible.example.com/vault");
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var createEnvironment = ServiceProvider.GetRequiredService<CreateEnvironment.Handler>();
        Staging = (await createEnvironment.HandleAsync(new CreateEnvironmentRequest("staging", null))).Uid;

        var createFolder = ServiceProvider.GetRequiredService<CreateFolder.Handler>();
        FolderUid = (await createFolder.HandleAsync(new CreateFolderRequest("Apps", null, null))).Uid;
    }

    protected async Task<Guid> CreateAsync(
        string value,
        DateTimeOffset? expiresAt,
        SecretValueOverride? @override = null,
        string name = "Db"
    )
    {
        var handler = ServiceProvider.GetRequiredService<CreateSecret.Handler>();
        var request = new CreateSecretRequest(FolderUid, name, value, @override == null ? [] : [@override])
        {
            ExpiresAt = expiresAt,
        };
        return (await handler.HandleAsync(request)).Uid;
    }

    protected async Task CreateTransformAsync()
    {
        await ServiceProvider
            .GetRequiredService<CreateTransform.Handler>()
            .HandleAsync(
                new CreateTransformRequest(
                    FolderUid,
                    "t",
                    [
                        new CreateTransformRequest.TransformStep(
                            "text",
                            TransformsGlobals.HandlerNames.Text,
                            new Dictionary<string, string?> { ["Expression"] = "unused", ["Value"] = "x" }
                        ),
                    ]
                )
            );
    }

    protected async Task UpdateAsync(Guid uid, string value, DateTimeOffset? expiresAt)
    {
        await ServiceProvider
            .GetRequiredService<UpdateSecret.Handler>()
            .HandleAsync(new UpdateSecretRequest(uid, "Db", value) { ExpiresAt = expiresAt });
    }

    protected async Task<IReadOnlyList<SecretVersionListItem>> ListVersionsAsync(Guid uid) =>
        (
            await ServiceProvider
                .GetRequiredService<SecretVersionList.Handler>()
                .HandleAsync(new SecretVersionListRequest(uid))
        ).Items;
}

/// <summary>
/// A secret's default value and each override can expire. Expired values are still served, with a warning.
/// </summary>
public class SecretExpirationTest : SecretExpirationTestBase
{
    [Test]
    public async Task Value_CarriesItsExpiry()
    {
        await CreateAsync("default", InDays(5.5));

        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));

        await Assert.That(value.Expiry!.IsExpiring).IsTrue();
        await Assert.That(value.Expiry.IsExpired).IsFalse();
        await Assert.That(value.Expiry.Describe(DateTimeOffset.UtcNow)).IsEqualTo("expires in 6 days");
    }

    [Test]
    public async Task ExpiredValue_IsStillServed()
    {
        await CreateAsync("default", InDays(-1));

        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));

        await Assert.That(value.Value).IsEqualTo("default");
        await Assert.That(value.Expiry!.IsExpired).IsTrue();
    }

    [Test]
    public async Task FarExpiry_IsNotExpiring()
    {
        await CreateAsync("default", InDays(100));

        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));

        await Assert.That(value.Expiry!.IsExpiring).IsFalse();
        await Assert.That(value.Expiry.IsExpired).IsFalse();
    }

    [Test]
    public async Task Override_ExpiresOnItsOwn()
    {
        var uid = await CreateAsync("default", null, new SecretValueOverride(Staging, "staging", InDays(-1)));

        var defaults = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        var staging = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db", "staging"));
        var detail = await ServiceProvider
            .GetRequiredService<GetSecret.Handler>()
            .HandleAsync(new GetSecretRequest(uid));

        await Assert.That(defaults.Expiry).IsNull();
        await Assert.That(staging.Expiry!.IsExpired).IsTrue();
        await Assert.That(detail.Expiry).IsNull();
        await Assert.That(detail.Overrides.Single().Expiry!.IsExpired).IsTrue();
    }

    [Test]
    public async Task ChangingOnlyTheExpiry_KeepsTheVersion()
    {
        var uid = await CreateAsync("default", InDays(-1));
        var expiresAt = InDays(30);

        await UpdateAsync(uid, "default", expiresAt);
        expiresAt = expiresAt.AddTicks(-(expiresAt.Ticks % TimeSpan.TicksPerSecond));

        var value = await GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(value.Version).IsEqualTo(1);
        await Assert.That(value.Expiry!.ExpiresAt).IsEqualTo(expiresAt);
        var versions = await ListVersionsAsync(uid);
        await Assert.That(versions.Single().Expiry!.ExpiresAt).IsEqualTo(expiresAt);
    }

    [Test]
    public async Task NewValue_GetsTheExpiryAsANewVersion()
    {
        var uid = await CreateAsync("old", InDays(-1));

        await UpdateAsync(uid, "rotated", InDays(90));

        var versions = await ListVersionsAsync(uid);
        await Assert.That(versions.Single(v => v.Version == 2).Expiry!.IsExpired).IsFalse();
        await Assert.That(versions.Single(v => v.Version == 1).Expiry!.IsExpired).IsTrue();
    }

    [Test]
    public async Task FolderItems_ShowTheExpiryOfTheEnvironment()
    {
        await CreateAsync("default", null, new SecretValueOverride(Staging, "staging", InDays(3)));
        var list = ServiceProvider.GetRequiredService<FolderItemList.Handler>();

        var defaults = await list.HandleAsync(new FolderItemListRequest(FolderUid));
        var staging = await list.HandleAsync(new FolderItemListRequest(FolderUid) { EnvironmentUid = Staging });

        await Assert.That(defaults.Items.Single().Expiry).IsNull();
        await Assert.That(staging.Items.Single().Expiry!.IsExpiring).IsTrue();
    }

    [Test]
    public async Task FolderItems_ShowTheSoonestExpiryOfTheOtherEnvironments()
    {
        var production = (
            await ServiceProvider
                .GetRequiredService<CreateEnvironment.Handler>()
                .HandleAsync(new CreateEnvironmentRequest("production", null))
        ).Uid;
        var request = new CreateSecretRequest(
            FolderUid,
            "Db",
            "default",
            [
                new SecretValueOverride(Staging, "staging", InDays(3)),
                new SecretValueOverride(production, "production", InDays(-1)),
            ]
        )
        {
            ExpiresAt = InDays(20),
        };
        var secret = (await ServiceProvider.GetRequiredService<CreateSecret.Handler>().HandleAsync(request)).Uid;
        var list = ServiceProvider.GetRequiredService<FolderItemList.Handler>();

        var defaults = (await list.HandleAsync(new FolderItemListRequest(FolderUid))).Items.Single();
        var staging = (
            await list.HandleAsync(new FolderItemListRequest(FolderUid) { EnvironmentUid = Staging })
        ).Items.Single();

        // the overrides, but not the default shown itself
        await Assert.That(defaults.OtherExpiry!.EnvironmentName).IsEqualTo("production");
        await Assert.That(defaults.OtherExpiry.Expiry.IsExpired).IsTrue();
        // the other override, and the default, which the environments without an override use
        await Assert.That(staging.OtherExpiry!.EnvironmentName).IsEqualTo("production");

        await ServiceProvider
            .GetRequiredService<RevokeSecretValue.Handler>()
            .HandleAsync(new RevokeSecretValueRequest(secret, "production"));
        staging = (
            await list.HandleAsync(new FolderItemListRequest(FolderUid) { EnvironmentUid = Staging })
        ).Items.Single();

        await Assert.That(staging.OtherExpiry!.EnvironmentName).IsNull();
        await Assert.That(staging.OtherExpiry.Expiry.IsExpiring).IsFalse();
    }

    [Test]
    public async Task FolderItems_WithoutOtherExpiries_HaveNoOtherExpiry()
    {
        await CreateAsync("default", null, new SecretValueOverride(Staging, "staging", InDays(3)));
        var list = ServiceProvider.GetRequiredService<FolderItemList.Handler>();

        var staging = (
            await list.HandleAsync(new FolderItemListRequest(FolderUid) { EnvironmentUid = Staging })
        ).Items.Single();

        await Assert.That(staging.OtherExpiry).IsNull();
    }

    [Test]
    public async Task ExpiringList_HasTheSoonOnes_SoonestFirst_WithoutRevokedOrReadless()
    {
        await CreateAsync("a", InDays(10), new SecretValueOverride(Staging, "s", InDays(-2)), name: "A");
        await CreateAsync("b", InDays(100), name: "B");
        var revoked = await CreateAsync("c", InDays(1), name: "C");
        await ServiceProvider
            .GetRequiredService<RevokeSecretValue.Handler>()
            .HandleAsync(new RevokeSecretValueRequest(revoked));
        var list = ServiceProvider.GetRequiredService<ExpiringSecretList.Handler>();

        var items = (await list.HandleAsync()).Items;

        await Assert
            .That(items.Select(i => (i.Path, i.Environment)))
            .IsEquivalentTo([("Apps/A", (string?)"staging"), ("Apps/A", null)]);
        await Assert.That(items[0].Expiry.IsExpired).IsTrue();

        UseNormalUser(Guid.NewGuid());
        await Assert.That((await list.HandleAsync()).Items).IsEmpty();
    }

    [Test]
    public async Task Transform_WarnsOfExpiringAndExpiredValues_OrFailsOnExpired()
    {
        await CreateAsync("p@ss", InDays(-1));
        await CreateAsync("key", InDays(2.5), name: "Key");
        await CreateTransformAsync();
        var execute = ServiceProvider.GetRequiredService<ExecuteTransform.Handler>();

        var warned = await execute.HandleAsync(new ExecuteTransformRequest("Apps/t", "${secret:Db} ${secret:Key}"));
        var failed = await execute.HandleAsync(
            new ExecuteTransformRequest("Apps/t", "${secret:Db}", FailOnExpired: true)
        );

        await Assert.That(warned.Success).IsTrue();
        await Assert.That(warned.Output).IsEqualTo("p@ss key");
        await Assert.That(warned.Warnings).Count().IsEqualTo(2);
        await Assert.That(warned.Warnings[0]).StartsWith("Apps/Db expired on ");
        await Assert.That(warned.Warnings[1]).IsEqualTo("Apps/Key expires in 3 days.");
        await Assert.That(failed.Success).IsFalse();
        await Assert.That(failed.Output).Contains("expired on");
    }

    [Test]
    public async Task Notifications_AreSentOncePerThreshold_ToTheFolderWriters()
    {
        var uid = await CreateAsync("default", InDays(3));
        var job = ActivatorUtilities.CreateInstance<SecretExpiryNotificationJob>(ServiceProvider);
        var writer = await EnsureUserAsync();

        await Assert.That(await job.NotifyAsync()).IsEqualTo(1);
        await Assert.That(await job.NotifyAsync()).IsEqualTo(0);
        var warning = EmailSender.Messages.Single();
        await Assert.That(warning.Email).IsEqualTo(writer.Email);
        await Assert.That(warning.Message.Subject).IsEqualTo("Credible: Apps/Db expires in 3 days");
        await Assert.That(warning.Message.Heading).IsEqualTo("A secret expires in 3 days");
        await Assert
            .That(warning.Message.Details.Select(d => (d.Label, d.Value)).Take(2))
            .IsEquivalentTo([("Secret", "Apps/Db"), ("Environment", "All (default value)")]);
        await Assert.That(warning.Message.Details[2].Label).IsEqualTo("Expires");
        await Assert
            .That(warning.Message.Action!.Url)
            .IsEqualTo($"https://credible.example.com/vault/secrets?folder={FolderUid}&item={uid}&type=Value");
        await Assert.That(warning.Message.Notes.Single()).Contains("write to the secret's folder");

        // once it has expired, the second mail is sent
        await DbContext
            .SecretValues.Where(v => v.Secret.Uid == uid)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.ExpiresAt, InDays(-1)));
        DbContext.ChangeTracker.Clear();
        await Assert.That(await job.NotifyAsync()).IsEqualTo(1);
        await Assert.That(await job.NotifyAsync()).IsEqualTo(0);
        await Assert.That(EmailSender.Messages[1].Message.Subject).StartsWith("Credible: Apps/Db expired on ");
        await Assert.That(EmailSender.Messages[1].Message.Details[2].Label).IsEqualTo("Expired");
    }

    [Test]
    public async Task Notifications_AreInTheLanguageOfEachRecipient()
    {
        await CreateAsync("default", InDays(3));
        var german = await EnsureUserAsync();
        german.Language = "de";
        var english = await EnsureUserAsync(Guid.NewGuid());
        await DbContext.SaveChangesAsync();
        var job = ActivatorUtilities.CreateInstance<SecretExpiryNotificationJob>(
            ServiceProvider,
            new TestOptions<SecretsOptions>(
                new SecretsOptions
                {
                    ExpiryNotificationRecipients =
                    [
                        german.Email!.ToUpperInvariant(),
                        english.Email!,
                        "team@example.com",
                    ],
                }
            )
        );

        await job.NotifyAsync();

        await Assert
            .That(EmailSender.Messages.Select(m => m.Message.Subject))
            .IsEquivalentTo([
                "Credible: Apps/Db läuft in 3 Tagen ab",
                "Credible: Apps/Db expires in 3 days",
                "Credible: Apps/Db expires in 3 days",
            ]);
        await Assert.That(EmailSender.Messages[0].Rendered.Html).Contains("<html lang=\"de\">");
    }

    [Test]
    public async Task Notifications_ToAFolderWriter_AreInTheirLanguage()
    {
        await CreateAsync("default", InDays(-1));
        (await EnsureUserAsync()).Language = "de";
        await DbContext.SaveChangesAsync();
        var job = ActivatorUtilities.CreateInstance<SecretExpiryNotificationJob>(ServiceProvider);

        await job.NotifyAsync();

        await Assert.That(EmailSender.Messages.Single().Message.Subject).EndsWith("abgelaufen");
    }

    [Test]
    public async Task Notifications_AreSentAgain_WhenTheExpiryChanges()
    {
        var uid = await CreateAsync("default", InDays(3));
        var job = ActivatorUtilities.CreateInstance<SecretExpiryNotificationJob>(ServiceProvider);
        await job.NotifyAsync();
        DbContext.ChangeTracker.Clear();

        await UpdateAsync(uid, "default", InDays(4));
        DbContext.ChangeTracker.Clear();

        await Assert.That(await job.NotifyAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task Notifications_ThatFail_AreTriedAgain()
    {
        await CreateAsync("default", InDays(3));
        var job = ActivatorUtilities.CreateInstance<SecretExpiryNotificationJob>(ServiceProvider);

        EmailSender.Fail = true;
        await Assert.That(await job.NotifyAsync()).IsEqualTo(0);
        EmailSender.Fail = false;
        await Assert.That(await job.NotifyAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task Notifications_IgnoreFarAndRevokedValues()
    {
        await CreateAsync("default", InDays(100));
        var revoked = await CreateAsync("c", InDays(1), name: "C");
        await ServiceProvider
            .GetRequiredService<RevokeSecretValue.Handler>()
            .HandleAsync(new RevokeSecretValueRequest(revoked));
        var job = ActivatorUtilities.CreateInstance<SecretExpiryNotificationJob>(ServiceProvider);

        await Assert.That(await job.NotifyAsync()).IsEqualTo(0);
        await Assert
            .That(await DbContext.SecretValues.AllAsync(v => v.ExpiryNotice == SecretExpiryNotice.None))
            .IsTrue();
    }
}

/// <summary>
/// With <see cref="SecretsOptions.BlockExpired"/>, expired values are refused like revoked ones.
/// </summary>
public class BlockedSecretExpirationTest : SecretExpirationTestBase
{
    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.Configure<SecretsOptions>(o => o.BlockExpired = true);
    }

    [Test]
    public async Task ExpiredValue_IsGone()
    {
        await CreateAsync("default", InDays(-1));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            GetValue.HandleAsync(new GetSecretValueRequest("Apps/Db"))
        );

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Gone);
        await Assert.That(exception.Message).StartsWith("Apps/Db expired on ");
    }

    [Test]
    public async Task ExpiredPlaceholder_IsSkipped_WithSkipRevoked()
    {
        await CreateAsync("default", InDays(-1));
        await CreateTransformAsync();
        var execute = ServiceProvider.GetRequiredService<ExecuteTransform.Handler>();

        var failed = await execute.HandleAsync(new ExecuteTransformRequest("Apps/t", "${secret:Db}"));
        var skipped = await execute.HandleAsync(
            new ExecuteTransformRequest("Apps/t", "${secret:Db}", SkipRevoked: true)
        );

        await Assert.That(failed.Success).IsFalse();
        await Assert.That(skipped.Output).IsEqualTo("${secret:Db}");
        await Assert.That(skipped.Warnings.Single()).EndsWith(". It was skipped.");
    }
}
