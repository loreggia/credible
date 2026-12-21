using Credible.Server.Features.Home;
using Credible.Server.Tests.Features.Clients;
using Credible.Server.Tests.Features.Secrets;

namespace Credible.Server.Tests.Features.Home;

public class HomeSetupQueryTest : FeatureTest<HomeSetupQuery.Handler>
{
    protected override bool UseAdminByDefault => true;

    [Test]
    public async Task Setup_NewServer_HasNothing()
    {
        var setup = await Handler.HandleAsync();

        await Assert.That(setup.HasSecrets).IsFalse();
        await Assert.That(setup.HasClients).IsFalse();
        await Assert.That(setup.IsSetUp).IsFalse();
    }

    [Test]
    public async Task Setup_SecretWithoutClient_IsNotSetUp()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db");

        var setup = await Handler.HandleAsync();

        await Assert.That(setup.HasSecrets).IsTrue();
        await Assert.That(setup.IsSetUp).IsFalse();
    }

    [Test]
    public async Task Setup_SecretAndClient_IsSetUp()
    {
        var folder = await ServiceProvider.CreateFolderAsync("App");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "db");
        await FederatedCredentialTestData.CreateClientAsync(ServiceProvider);

        // about the server, so it's the same for a user who may read neither
        UseNormalUser(Guid.NewGuid());
        var setup = await Handler.HandleAsync();

        await Assert.That(setup.IsSetUp).IsTrue();
    }
}
