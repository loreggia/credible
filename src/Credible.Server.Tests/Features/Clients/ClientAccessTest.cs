using Credible.Server.Features.Clients;
using Credible.Shared;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

/// <summary>
/// The rules that every change to a client follows: the server's own clients (admin UI, CLI) can't be changed, changes
/// need Write on Clients, and a change made meanwhile by someone else is a conflict.
/// </summary>
public class ClientAccessTest : FeatureTest
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    [Arguments(SharedGlobals.UiClientId)]
    // the CLI's credible login: deleting it would sign out every developer
    [Arguments(SharedGlobals.CliClientId)]
    public async Task ServersOwnClients_CannotBeChanged(string clientId)
    {
        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        await applicationManager.CreateAsync(
            new OpenIddictApplicationDescriptor { ClientId = clientId, DisplayName = "UI" }
        );

        foreach (var change in Changes(clientId, "key"))
        {
            await Assert
                .ThrowsAsync<ApiException>(change)
                .And.HasProperty(ex => ex.StatusCode)
                .IsEqualTo(HttpStatusCode.NotFound);
        }

        await Assert.That(await applicationManager.FindByClientIdAsync(clientId)).IsNotNull();
    }

    [Test]
    public async Task Changes_NeedWriteOnClients()
    {
        var client = await Get<CreateClient.Handler>().HandleAsync(new CreateClientRequest("Test"));

        UseNormalUser(Guid.NewGuid());
        await GrantAreaAsync(PermissionArea.Clients, PermissionLevel.Read);

        foreach (var change in Changes(client.Id, client.Key.Id))
        {
            await Assert
                .ThrowsAsync<ApiException>(change)
                .And.HasProperty(ex => ex.StatusCode)
                .IsEqualTo(HttpStatusCode.Forbidden);
        }
    }

    [Test]
    public async Task ChangeMadeMeanwhile_IsAConflict()
    {
        var client = await Get<CreateClient.Handler>().HandleAsync(new CreateClientRequest("Test"));

        // another request read the client before this one changed it
        await using var otherRequest = ServiceProvider.CreateAsyncScope();
        var otherManager = otherRequest.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var stale = (await otherManager.FindByClientIdAsync(client.Id))!;
        var descriptor = new OpenIddictApplicationDescriptor();
        await otherManager.PopulateAsync(descriptor, stale);

        await Get<AddClientKey.Handler>().HandleAsync(new AddClientKeyRequest(client.Id));

        descriptor.DisplayName = "Renamed";
        await Assert
            .ThrowsAsync<ApiException>(() => ClientKeys.UpdateAsync(otherManager, stale, descriptor, default))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
    }

    private IEnumerable<Func<Task>> Changes(string clientId, string keyId)
    {
        yield return () => Get<UpdateClient.Handler>().HandleAsync(new UpdateClientRequest(clientId, "Renamed"));
        yield return () => Get<AddClientKey.Handler>().HandleAsync(new AddClientKeyRequest(clientId));
        yield return () => Get<RemoveClientKey.Handler>().HandleAsync(new RemoveClientKeyRequest(clientId, keyId));
        yield return () => Get<RegenerateClientKey.Handler>().HandleAsync(new RegenerateClientKeyRequest(clientId));
        yield return () => Get<DeleteClient.Handler>().HandleAsync(new DeleteClientRequest(clientId));
    }

    private T Get<T>()
        where T : notnull => ServiceProvider.GetRequiredService<T>();
}
