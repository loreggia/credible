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

        var expected = new[] { (client1.Id, client1.Name), (client2.Id, client2.Name) };
        await Assert
            .That(response.Items.Select(i => (i.Id, i.Name)))
            .IsEquivalentTo(expected, CollectionOrdering.Matching);

        request = new ClientListRequest { PageSize = 2, PageIndex = 1 };
        response = await Handler.HandleAsync(request);

        await Assert.That(response.TotalCount).IsEqualTo(4);
        expected = [(client2.Id, client2.Name), (client3.Id, client3.Name)];
        await Assert
            .That(response.Items.Select(i => (i.Id, i.Name)))
            .IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetList_LeavesOutTheServersOwnClients()
    {
        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        await applicationManager.CreateAsync(
            new OpenIddictApplicationDescriptor { ClientId = SharedGlobals.UiClientId, DisplayName = "A UI" }
        );
        await applicationManager.CreateAsync(
            new OpenIddictApplicationDescriptor { ClientId = SharedGlobals.CliClientId, DisplayName = "A CLI" }
        );
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client1 = await createClientHandler.HandleAsync(new CreateClientRequest("B 1"));
        var client2 = await createClientHandler.HandleAsync(new CreateClientRequest("B 2"));

        var response = await Handler.HandleAsync(new ClientListRequest { PageSize = 2, PageIndex = 0 });

        await Assert.That(response.TotalCount).IsEqualTo(2);
        var expected = new[] { (client1.Id, client1.Name), (client2.Id, client2.Name) };
        await Assert
            .That(response.Items.Select(i => (i.Id, i.Name)))
            .IsEquivalentTo(expected, CollectionOrdering.Matching);
    }

    [Test]
    public async Task GetList_ListsTheKeys()
    {
        var createClientHandler = ServiceProvider.GetRequiredService<CreateClient.Handler>();
        var client = await createClientHandler.HandleAsync(new CreateClientRequest("Test"));
        var added = await ServiceProvider
            .GetRequiredService<AddClientKey.Handler>()
            .HandleAsync(new AddClientKeyRequest(client.Id));

        var response = await Handler.HandleAsync(new ClientListRequest());

        var item = response.Items.Single();
        await Assert.That(item.Keys.Select(k => k.Id)).IsEquivalentTo([client.Key.Id, added.Key.Id]);
        await Assert.That(item.Keys.All(k => k.Algorithm == "ES256" && k.AddedAt != null)).IsTrue();
    }

    [Test]
    public async Task GetList_CountsTheFederatedCredentials()
    {
        var withCredentials = await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "A");
        await FederatedCredentialTestData.CreateClientAsync(ServiceProvider, "B");
        var addHandler = ServiceProvider.GetRequiredService<AddFederatedCredential.Handler>();
        await addHandler.HandleAsync(FederatedCredentialTestData.GitHub(withCredentials));
        await addHandler.HandleAsync(
            FederatedCredentialTestData.GitHub(withCredentials, subject: "repo:org/repo:pull_request")
        );

        var response = await Handler.HandleAsync(new ClientListRequest());

        await Assert
            .That(response.Items.Select(i => (i.Name, i.FederatedCredentialCount)))
            .IsEquivalentTo([("A", 2), ("B", 0)], CollectionOrdering.Matching);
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
