using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using static Credible.Server.Tests.Features.Clients.FederatedCredentialTestData;

namespace Credible.Server.Tests.Features.Clients;

public class FederatedCredentialListTest : FeatureTest<FederatedCredentialList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    private AddFederatedCredential.Handler AddHandler =>
        ServiceProvider.GetRequiredService<AddFederatedCredential.Handler>();

    [Test]
    public async Task List_ReturnsTheClientsCredentials_ByName()
    {
        var clientId = await CreateClientAsync(ServiceProvider, "First");
        var otherId = await CreateClientAsync(ServiceProvider, "Second");
        await AddHandler.HandleAsync(GitHub(clientId, name: "B", subject: "repo:org/repo:pull_request"));
        await AddHandler.HandleAsync(GitHub(clientId, name: "A"));
        await AddHandler.HandleAsync(GitHub(otherId, name: "Other"));

        var list = await Handler.HandleAsync(new FederatedCredentialListRequest(clientId));

        await Assert
            .That(list.Select(c => c.Name))
            .IsEquivalentTo(["A", "B"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task List_WithReadPermission_IsAllowed()
    {
        var clientId = await CreateClientAsync(ServiceProvider);
        UseNormalUser(Guid.NewGuid());
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Read);

        var list = await Handler.HandleAsync(new FederatedCredentialListRequest(clientId));

        await Assert.That(list).IsEmpty();
    }

    [Test]
    public async Task List_OfUnknownClient_IsNotFound()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new FederatedCredentialListRequest("unknown")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }
}
