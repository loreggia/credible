using Credible.Server.Features.Clients;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class RemoveClientKeyTest : FeatureTest<RemoveClientKey.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    public async Task RemoveKey_KeepsTheOtherKeys()
    {
        var client = await ServiceProvider
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest("Test"));
        var added = await ServiceProvider
            .GetRequiredService<AddClientKey.Handler>()
            .HandleAsync(new AddClientKeyRequest(client.Id));

        await Handler.HandleAsync(new RemoveClientKeyRequest(client.Id, client.Key.Id));

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await applicationManager.FindByClientIdAsync(client.Id);
        var set = await applicationManager.GetJsonWebKeySetAsync(application!);
        await Assert.That(set!.Keys.Select(k => k.Kid)).IsEquivalentTo([added.Key.Id]);
        var properties = await applicationManager.GetPropertiesAsync(application!);
        await Assert.That(properties[ClientKeys.AddedAtProperty].ToString()).DoesNotContain(client.Key.Id);
    }

    [Test]
    public async Task RemoveKey_TheLastOne_IsAConflict()
    {
        var client = await ServiceProvider
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest("Test"));

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new RemoveClientKeyRequest(client.Id, client.Key.Id)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task RemoveKey_NonExisting_IsNotFound()
    {
        var client = await ServiceProvider
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest("Test"));

        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new RemoveClientKeyRequest(client.Id, "asdf")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new RemoveClientKeyRequest("asdf", client.Key.Id)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new RemoveClientKeyRequest("", "a")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new RemoveClientKeyRequest("a", "")));
    }
}
