using Credible.Server.Features.Clients;
using Credible.Shared;
using Credible.Shared.Authentication;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class AddClientKeyTest : FeatureTest<AddClientKey.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    public async Task AddKey_KeepsTheOtherKeys()
    {
        var client = await CreateClientAsync();
        using var key = ClientKey.Generate();

        var response = await Handler.HandleAsync(new AddClientKeyRequest(client.Id, key.ExportPublicKeyPem()));

        await Assert.That(response.Key.Id).IsEqualTo(key.Thumbprint);
        await Assert.That(response.PrivateKey).IsNull();
        await Assert.That(await GetKeyIdsAsync(client.Id)).IsEquivalentTo([client.Key.Id, key.Thumbprint]);
    }

    [Test]
    public async Task AddKey_Generated_ReturnsThePrivateKey()
    {
        var client = await CreateClientAsync();

        var response = await Handler.HandleAsync(new AddClientKeyRequest(client.Id));

        using var privateKey = ClientKey.ImportPem(response.PrivateKey!);
        await Assert.That(privateKey.Thumbprint).IsEqualTo(response.Key.Id);
        await Assert.That(await GetKeyIdsAsync(client.Id)).IsEquivalentTo([client.Key.Id, response.Key.Id]);
    }

    [Test]
    public async Task AddKey_Twice_IsAConflict()
    {
        using var key = ClientKey.Generate();
        var client = await ServiceProvider
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest("Test", key.ExportPublicKeyPem()));

        await Assert
            .ThrowsAsync<ApiException>(() =>
                Handler.HandleAsync(new AddClientKeyRequest(client.Id, key.ExportPublicKeyPem()))
            )
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task AddKey_NonExisting_OrTheUiClient_IsNotFound()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new AddClientKeyRequest("asdf")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        await applicationManager.CreateAsync(
            new OpenIddictApplicationDescriptor { ClientId = SharedGlobals.UiClientId, DisplayName = "UI" }
        );
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new AddClientKeyRequest(SharedGlobals.UiClientId)))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Validation()
    {
        using var key = ClientKey.Generate();

        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new AddClientKeyRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new AddClientKeyRequest("asdf", key.ExportPrivateKeyPem()))
        );
    }

    private Task<CreateClientResponse> CreateClientAsync()
    {
        return ServiceProvider.GetRequiredService<CreateClient.Handler>().HandleAsync(new CreateClientRequest("Test"));
    }

    private async Task<IEnumerable<string>> GetKeyIdsAsync(string clientId)
    {
        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await applicationManager.FindByClientIdAsync(clientId);
        var set = await applicationManager.GetJsonWebKeySetAsync(application!);
        return set!.Keys.Select(k => k.Kid);
    }
}
