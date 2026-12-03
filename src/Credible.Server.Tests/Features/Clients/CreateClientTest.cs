using Credible.Server.Features.Clients;
using Credible.Shared.Authentication;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using OpenIddict.Abstractions;

namespace Credible.Server.Tests.Features.Clients;

public class CreateClientTest : FeatureTest<CreateClient.Handler>
{
    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Clients, PermissionLevel.Write)];

    [Test]
    public async Task CreateClient_GeneratesAKeyPair()
    {
        var response = await Handler.HandleAsync(new CreateClientRequest("Test"));

        await Assert.That(response.Name).IsEqualTo("Test");
        await Assert.That(response.Id).IsNotNullOrEmpty();
        await Assert.That(response.Key.Algorithm).IsEqualTo(ClientKey.EcdsaAlgorithm);
        await Assert.That(response.PrivateKey).IsNotNull().And.Contains("-----BEGIN PRIVATE KEY-----");

        // the private key belongs to the stored public key
        using var privateKey = ClientKey.ImportPem(response.PrivateKey!);
        await Assert.That(privateKey.Thumbprint).IsEqualTo(response.Key.Id);

        var applicationManager = ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await applicationManager.FindByClientIdAsync(response.Id);
        Assert.NotNull(application);
        await Assert.That(await applicationManager.HasClientTypeAsync(application, "confidential")).IsTrue();
        await Assert
            .That(
                (
                    (OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreApplication)application
                ).ClientSecret
            )
            .IsNull();

        var set = await applicationManager.GetJsonWebKeySetAsync(application);
        await Assert.That(set!.Keys.Select(k => k.Kid)).IsEquivalentTo([response.Key.Id]);
        // only the public key is stored
        await Assert.That(set.Keys.Single().HasPrivateKey).IsFalse();
    }

    [Test]
    public async Task CreateClient_WithAPublicKey_StoresIt()
    {
        using var key = ClientKey.Generate();

        var response = await Handler.HandleAsync(new CreateClientRequest("Test", key.ExportPublicKeyPem()));

        await Assert.That(response.PrivateKey).IsNull();
        await Assert.That(response.Key.Id).IsEqualTo(key.Thumbprint);
    }

    [Test]
    public async Task CreateClient_WithAnRsaJsonWebKey_StoresIt()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        using var key = ClientKey.ImportPem(rsa.ExportSubjectPublicKeyInfoPem());
        var publicJwk = key.ToPublicJsonWebKey();
        var jwk = $$"""{"kty":"RSA","n":"{{publicJwk.N}}","e":"{{publicJwk.E}}"}""";

        var response = await Handler.HandleAsync(new CreateClientRequest("Test", jwk));

        await Assert.That(response.Key.Id).IsEqualTo(key.Thumbprint);
        await Assert.That(response.Key.Algorithm).IsEqualTo(ClientKey.RsaAlgorithm);
    }

    [Test]
    public async Task Validation()
    {
        using var key = ClientKey.Generate();

        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateClientRequest("")));
        await Assert.ThrowsAsync<ValidationException>(() => Handler.HandleAsync(new CreateClientRequest(null!)));
        await Assert.ThrowsAsync<ValidationException>(() =>
            Handler.HandleAsync(new CreateClientRequest("Test", "not a key"))
        );
        // a private key is refused, so it's never stored
        await Assert
            .ThrowsAsync<ValidationException>(() =>
                Handler.HandleAsync(new CreateClientRequest("Test", key.ExportPrivateKeyPem()))
            )
            .And.HasMessageContaining("private key");
        // so is an RSA private key as JWK, with the same message rather than one about the format
        await Assert
            .ThrowsAsync<ValidationException>(() =>
                Handler.HandleAsync(
                    new CreateClientRequest("Test", """{"kty":"RSA","n":"AQAB","e":"AQAB","d":"AQAB"}""")
                )
            )
            .And.HasMessageContaining("paste the public key only");
    }
}
