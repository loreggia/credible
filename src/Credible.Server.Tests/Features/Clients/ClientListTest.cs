using Credible.Server.Features.Clients;
using Credible.Shared;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using OpenIddict.Abstractions;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Features.Clients;

public class ClientListTest : FeatureTest<ClientList.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    public async Task GetList_Paged_Filtered()
    {
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client3 = await createClientHandler.HandleAsync(new CreateClientRequest("Test 3"));
        var client1 = await createClientHandler.HandleAsync(new CreateClientRequest("Test 1"));
        var client2 = await createClientHandler.HandleAsync(new CreateClientRequest("Test 2"));
        await createClientHandler.HandleAsync(new CreateClientRequest("ASDF"));

        var request = new ClientListRequest
        {
            PageSize = 2,
            PageIndex = 0,
            Filter = "test",
        };
        var response = await Handler.HandleAsync(request);

        await Assert.That(response.TotalCount).IsEqualTo(3);

        var expected = new[]
        {
            new ClientListItem(client1.Id, client1.Name),
            new ClientListItem(client2.Id, client2.Name),
        };
        await Assert.That(response.Items).IsEquivalentTo(expected, CollectionOrdering.Matching);

        request = new ClientListRequest { PageSize = 2, PageIndex = 1 };
        response = await Handler.HandleAsync(request);

        await Assert.That(response.TotalCount).IsEqualTo(4);
        expected = [new ClientListItem(client2.Id, client2.Name), new ClientListItem(client3.Id, client3.Name)];
        await Assert.That(response.Items).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetList_LeavesOutTheUiClient()
    {
        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        await applicationManager.CreateAsync(
            new OpenIddictApplicationDescriptor { ClientId = SharedGlobals.UiClientId, DisplayName = "A UI" }
        );
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client1 = await createClientHandler.HandleAsync(new CreateClientRequest("B 1"));
        var client2 = await createClientHandler.HandleAsync(new CreateClientRequest("B 2"));

        var response = await Handler.HandleAsync(new ClientListRequest { PageSize = 2, PageIndex = 0 });

        await Assert.That(response.TotalCount).IsEqualTo(2);
        var expected = new[]
        {
            new ClientListItem(client1.Id, client1.Name),
            new ClientListItem(client2.Id, client2.Name),
        };
        await Assert.That(response.Items).IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Validate()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new ClientListRequest { PageSize = -1 })
        );
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new ClientListRequest { PageIndex = -1 })
        );
    }
}
