using Credible.Server.Features.Clients;
using Credible.Shared.Authentication;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class RegenerateClientKeyTest : FeatureTest<RegenerateClientKey.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    public async Task NonExisting()
    {
        await Assert
            .ThrowsAsync<ApiException>(() => Handler.HandleAsync(new RegenerateClientKeyRequest("asdf")))
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task RegenerateKey_ReplacesAllKeys()
    {
        var client = await ServiceProvider
            .GetRequiredService<CreateClient.Handler>()
            .HandleAsync(new CreateClientRequest("Test"));
        await ServiceProvider
            .GetRequiredService<AddClientKey.Handler>()
            .HandleAsync(new AddClientKeyRequest(client.Id));

        var response = await Handler.HandleAsync(new RegenerateClientKeyRequest(client.Id));

        await Assert.That(response.Key.Id).IsNotEqualTo(client.Key.Id);
        using var privateKey = ClientKey.ImportPem(response.PrivateKey!);
        await Assert.That(privateKey.Thumbprint).IsEqualTo(response.Key.Id);

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await applicationManager.FindByClientIdAsync(client.Id);
        var set = await applicationManager.GetJsonWebKeySetAsync(application!);
        await Assert.That(set!.Keys.Select(k => k.Kid)).IsEquivalentTo([response.Key.Id]);
    }

    [Test]
    public async Task Validation()
    {
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new RegenerateClientKeyRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new RegenerateClientKeyRequest(null!)));
    }
}
