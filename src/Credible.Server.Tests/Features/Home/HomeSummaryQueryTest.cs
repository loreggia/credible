using Credible.Server.Features.Environments;
using Credible.Server.Features.Folders;
using Credible.Server.Features.Home;
using Credible.Server.Tests.Features.Clients;
using Credible.Server.Tests.Features.Secrets;
using Credible.Server.Tests.Features.Transforms;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Tests.Features.Home;

public class HomeSummaryQueryTest : FeatureTest<HomeSummaryQuery.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task Summary_Admin_CountsEverything()
    {
        var app = await ServiceProvider.CreateFolderAsync("App");
        var other = await ServiceProvider.CreateFolderAsync("Other");
        await ServiceProvider.CreateSecretAsync(app.Uid, "db");
        await ServiceProvider.CreateSecretAsync(app.Uid, "api");
        await ServiceProvider.CreateSecretAsync(other.Uid, "key");
        await ServiceProvider.CreateTransformAsync("appsettings");
        await ServiceProvider
            .GetRequiredService<CreateEnvironment.Handler>()
            .HandleAsync(new CreateEnvironmentRequest("staging", null, 0));
        await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "Pipeline");

        var summary = await Handler.HandleAsync();

        await Assert.That(summary.Secrets).IsEqualTo(3);
        // the transform's own folder is created with it
        await Assert.That(summary.Folders).IsEqualTo(3);
        await Assert.That(summary.Transforms).IsEqualTo(1);
        await Assert.That(summary.Environments).IsEqualTo(1);
        await Assert.That(summary.Clients).IsEqualTo(1);
        await Assert.That(summary.Users).IsNotNull();
        await Assert.That(summary.UserGroups).IsEqualTo(0);
    }

    [Test]
    public async Task Summary_NormalUser_CountsOnlyWhatTheyMaySee()
    {
        var app = await ServiceProvider.CreateFolderAsync("App");
        var other = await ServiceProvider.CreateFolderAsync("Other");
        await ServiceProvider.CreateSecretAsync(app.Uid, "db");
        await ServiceProvider.CreateSecretAsync(other.Uid, "key");
        await ServiceProvider.CreateSecretAsync(other.Uid, "cert");
        await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "Pipeline");

        var userUid = Guid.NewGuid();
        await EnsureUserAsync(userUid);
        await ServiceProvider
            .GetRequiredService<UpdatePermissions.Handler>()
            .HandleAsync(
                new UpdateFolderPermissionsRequest(
                    app.Uid,
                    [new PermissionUpdateItem(null, userUid, PermissionType.User, PermissionLevel.Read)]
                )
            );
        UseNormalUser(userUid);

        var summary = await Handler.HandleAsync();

        await Assert.That(summary.Secrets).IsEqualTo(1);
        await Assert.That(summary.Folders).IsEqualTo(1);
        await Assert.That(summary.Transforms).IsEqualTo(0);
        await Assert.That(summary.Clients).IsNull();
        await Assert.That(summary.Users).IsNull();
        await Assert.That(summary.UserGroups).IsNull();
    }

    [Test]
    public async Task Summary_ClientsArea_CountsClients()
    {
        await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "Pipeline");
        await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "Deploy");
        UseNormalUser();
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Read);

        var summary = await Handler.HandleAsync();

        // the server's own clients aren't counted
        await Assert.That(summary.Clients).IsEqualTo(2);
        await Assert.That(summary.Users).IsNull();
    }
}
