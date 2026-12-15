using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class DeleteClientTest : FeatureTest<DeleteClient.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    public async Task Delete()
    {
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client = await createClientHandler.HandleAsync(new CreateClientRequest("Test"));

        var request = new DeleteClientRequest(client.Id);
        await Handler.HandleAsync(request);

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var app = await applicationManager.FindByClientIdAsync(client.Id);
        Assert.Null(app);
    }

    [Test]
    public async Task Delete_RemovesTheFederatedCredentials()
    {
        var clientId = await FederatedCredentialTestData.CreateClientAsync(ServiceProvider);
        var otherId = await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "Other");
        var addHandler = ServiceProvider.GetRequiredService<AddFederatedCredential.Handler>();
        await addHandler.HandleAsync(FederatedCredentialTestData.GitHub(clientId));
        var kept = await addHandler.HandleAsync(FederatedCredentialTestData.GitHub(otherId));

        await Handler.HandleAsync(new DeleteClientRequest(clientId));

        var uids = await DbContext.FederatedCredentials.Select(c => c.Uid).ToListAsync();
        await Assert.That(uids).IsEquivalentTo([kept.Uid]);
    }

    [Test]
    public async Task DeleteNonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new DeleteClientRequest("test")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteClientRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new DeleteClientRequest(null!)));
    }
}
