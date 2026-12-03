using Credible.Shared.Authentication;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Credible.Shared.Tests.Authentication;

public class ClientAssertionTest
{
    [Test]
    public async Task Create_SignsTheHeaderAndClaims()
    {
        using var key = ClientKey.Generate();
        using var publicKey = ClientKey.ImportPem(key.ExportPublicKeyPem());
        var now = DateTimeOffset.UtcNow;

        var assertion = ClientAssertion.Create(key, "client-id", "https://credible.test/", now);

        var result = await ValidateAsync(assertion, publicKey, "https://credible.test/");
        await Assert.That(result.Exception).IsNull();
        await Assert.That(result.IsValid).IsTrue();

        var token = (JsonWebToken)result.SecurityToken;
        await Assert.That(token.Alg).IsEqualTo("ES256");
        await Assert.That(token.Typ).IsEqualTo("client-authentication+jwt");
        await Assert.That(token.Kid).IsEqualTo(key.Thumbprint);
        await Assert.That(token.Issuer).IsEqualTo("client-id");
        await Assert.That(token.Subject).IsEqualTo("client-id");
        await Assert.That(token.Audiences).IsEquivalentTo(["https://credible.test/"]);
        await Assert.That(token.Id).IsNotNullOrEmpty();
        await Assert.That(token.GetPayloadValue<long>("iat")).IsEqualTo(now.ToUnixTimeSeconds());
        await Assert.That(token.GetPayloadValue<long>("exp")).IsEqualTo(now.AddMinutes(2).ToUnixTimeSeconds());
    }

    [Test]
    public async Task Create_WithAnRsaKey_SignsWithRs256()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        using var key = ClientKey.ImportPem(rsa.ExportPkcs8PrivateKeyPem());
        using var publicKey = ClientKey.ImportPem(key.ExportPublicKeyPem());

        var assertion = ClientAssertion.Create(key, "c", "https://a/", DateTimeOffset.UtcNow);

        var result = await ValidateAsync(assertion, publicKey, "https://a/");
        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(((JsonWebToken)result.SecurityToken).Alg).IsEqualTo("RS256");
    }

    [Test]
    public async Task Create_WithAnotherKey_DoesNotValidate()
    {
        using var key = ClientKey.Generate();
        using var otherKey = ClientKey.Generate();

        var assertion = ClientAssertion.Create(otherKey, "c", "https://a/", DateTimeOffset.UtcNow);

        var result = await ValidateAsync(assertion, key, "https://a/");
        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task Create_UsesANewJtiEachTime()
    {
        using var key = ClientKey.Generate();

        var first = ClientAssertion.Create(key, "c", "https://a/", DateTimeOffset.UtcNow);
        var second = ClientAssertion.Create(key, "c", "https://a/", DateTimeOffset.UtcNow);

        await Assert.That(new JsonWebToken(first).Id).IsNotEqualTo(new JsonWebToken(second).Id);
    }

    [Test]
    public async Task Create_WithoutAPrivateKey_Throws()
    {
        using var key = ClientKey.Generate();
        using var publicKey = ClientKey.ImportPem(key.ExportPublicKeyPem());

        await Assert
            .That(() => ClientAssertion.Create(publicKey, "c", "https://a/", DateTimeOffset.UtcNow))
            .Throws<InvalidOperationException>();
    }

    private static Task<TokenValidationResult> ValidateAsync(string assertion, ClientKey key, string audience)
    {
        return new JsonWebTokenHandler().ValidateTokenAsync(
            assertion,
            new TokenValidationParameters
            {
                ValidTypes = [ClientAssertion.TokenType],
                ValidateIssuer = false,
                ValidAudience = audience,
                IssuerSigningKey = key.SecurityKey,
            }
        );
    }
}
