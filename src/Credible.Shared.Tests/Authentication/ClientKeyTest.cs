using System.Security.Cryptography;
using Credible.Shared.Authentication;

namespace Credible.Shared.Tests.Authentication;

public class ClientKeyTest
{
    [Test]
    public async Task Generate_CreatesAnEs256KeyPair()
    {
        using var key = ClientKey.Generate();

        await Assert.That(key.Algorithm).IsEqualTo(ClientKey.EcdsaAlgorithm);
        await Assert.That(key.HasPrivateKey).IsTrue();
    }

    [Test]
    public async Task Pem_RoundTrips_WithTheSameThumbprint()
    {
        using var key = ClientKey.Generate();

        using var privateKey = ClientKey.ImportPem(key.ExportPrivateKeyPem());
        using var publicKey = ClientKey.ImportPem(key.ExportPublicKeyPem());

        await Assert.That(privateKey.HasPrivateKey).IsTrue();
        await Assert.That(publicKey.HasPrivateKey).IsFalse();
        await Assert.That(privateKey.Thumbprint).IsEqualTo(key.Thumbprint);
        await Assert.That(publicKey.Thumbprint).IsEqualTo(key.Thumbprint);
    }

    [Test]
    public async Task OtherPemForms_AreRead()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var rsa = RSA.Create(2048);

        using var sec1 = ClientKey.ImportPem(ecdsa.ExportECPrivateKeyPem());
        using var pkcs1 = ClientKey.ImportPem(rsa.ExportRSAPrivateKeyPem());
        using var pkcs1Public = ClientKey.ImportPem(rsa.ExportRSAPublicKeyPem());

        await Assert.That(sec1.HasPrivateKey).IsTrue();
        await Assert.That(pkcs1.Algorithm).IsEqualTo(ClientKey.RsaAlgorithm);
        await Assert.That(pkcs1Public.HasPrivateKey).IsFalse();
        await Assert.That(pkcs1Public.Thumbprint).IsEqualTo(pkcs1.Thumbprint);
    }

    [Test]
    public async Task Thumbprint_MatchesRfc7638()
    {
        // the example of RFC 7638, section 3.1
        const string Jwk = """
            {
              "kty": "RSA",
              "n": "0vx7agoebGcQSuuPiLJXZptN9nndrQmbXEps2aiAFbWhM78LhWx4cbbfAAtVT86zwu1RK7aPFFxuhDR1L6tSoc_BJECPebWKRXjBZCiFV4n3oknjhMstn64tZ_2W-5JsGY4Hc5n9yBXArwl93lqt7_RN5w6Cf0h4QyQ5v-65YGjQR0_FDW2QvzqY368QQMicAtaSqzs8KJZgnYb9c7d0zgdAZHzu6qMQvRL5hajrn1n91CbOpbISD08qNLyrdkt-bFTWhAI4vMQFh6WeZu0fM4lFd2NcRwr3XPksINHaQ-G_xBniIqbw0Ls1jF44-csFCur-kEgU8awapJzKnqDKgw",
              "e": "AQAB",
              "alg": "RS256",
              "kid": "2011-04-29"
            }
            """;

        using var key = ClientKey.Import(Jwk);

        await Assert.That(key.Thumbprint).IsEqualTo("NzbLsXh8uDCcd-6MNwXF4W_7noWXFZAfHkxZsRGC9Xs");
    }

    [Test]
    public async Task JsonWebKey_RoundTrips()
    {
        using var key = ClientKey.Generate();
        var jwk = key.ToPublicJsonWebKey();

        using var imported = ClientKey.Import($$"""{"kty":"EC","crv":"{{jwk.Crv}}","x":"{{jwk.X}}","y":"{{jwk.Y}}"}""");

        await Assert.That(jwk.Kid).IsEqualTo(key.Thumbprint);
        await Assert.That(jwk.Alg).IsEqualTo("ES256");
        await Assert.That(jwk.Use).IsEqualTo("sig");
        await Assert.That(jwk.HasPrivateKey).IsFalse();
        await Assert.That(imported.HasPrivateKey).IsFalse();
        await Assert.That(imported.Thumbprint).IsEqualTo(key.Thumbprint);
    }

    [Test]
    public async Task PublicJsonWebKey_OfAnRsaPrivateKey_HasNoPrivateParameters()
    {
        using var rsa = RSA.Create(2048);
        using var key = ClientKey.ImportPem(rsa.ExportPkcs8PrivateKeyPem());

        var jwk = key.ToPublicJsonWebKey();

        await Assert.That(jwk.HasPrivateKey).IsFalse();
        await Assert.That(new[] { jwk.D, jwk.P, jwk.Q, jwk.DP, jwk.DQ, jwk.QI }).All().Satisfy(v => v.IsNull());
        await Assert.That(jwk.Alg).IsEqualTo("RS256");
    }

    [Test]
    public async Task EcdsaPrivateJsonWebKey_IsRead()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = ecdsa.ExportParameters(includePrivateParameters: true);
        var json =
            $$"""{"kty":"EC","crv":"P-256","x":"{{Encode(p.Q.X!)}}","y":"{{Encode(p.Q.Y!)}}","d":"{{Encode(p.D!)}}"}""";

        using var key = ClientKey.Import(json);

        await Assert.That(key.HasPrivateKey).IsTrue();
        await Assert.That(key.ExportPublicKeyPem()).IsEqualTo(ecdsa.ExportSubjectPublicKeyInfoPem());
    }

    [Test]
    public async Task PublicKey_CannotSign()
    {
        using var key = ClientKey.Generate();
        using var publicKey = ClientKey.ImportPem(key.ExportPublicKeyPem());

        await Assert.That(() => publicKey.CreateSigningCredentials()).Throws<InvalidOperationException>();
        await Assert.That(() => publicKey.ExportPrivateKeyPem()).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task SameKey_ReadAgainAfterDispose_StillSigns()
    {
        var pem = ClientKey.Generate().ExportPrivateKeyPem();
        using (var first = ClientKey.ImportPem(pem))
        {
            ClientAssertion.Create(first, "c", "https://a/", DateTimeOffset.UtcNow);
        }

        using var second = ClientKey.ImportPem(pem);

        await Assert.That(ClientAssertion.Create(second, "c", "https://a/", DateTimeOffset.UtcNow)).IsNotEmpty();
    }

    [Test]
    public async Task UnsupportedKeys_AreRefused()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        using var rsa1024 = RSA.Create(1024);
        using var rsa = RSA.Create(2048);
        var encrypted = rsa.ExportEncryptedPkcs8PrivateKeyPem(
            "pw",
            new PbeParameters(PbeEncryptionAlgorithm.Aes128Cbc, HashAlgorithmName.SHA256, 1000)
        );
        var rsaPrivateJwk = $$"""{"kty":"RSA","n":"AQAB","e":"AQAB","d":"AQAB"}""";

        await Assert.That(() => ClientKey.ImportPem(p384.ExportSubjectPublicKeyInfoPem())).Throws<FormatException>();
        await Assert
            .That(() => ClientKey.ImportPem(rsa1024.ExportSubjectPublicKeyInfoPem()))
            .Throws<FormatException>()
            .WithMessageContaining("2048");
        await Assert
            .That(() => ClientKey.ImportPem(encrypted))
            .Throws<FormatException>()
            .WithMessageContaining("Encrypted");
        await Assert
            .That(() => ClientKey.ImportPem("-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----"))
            .Throws<FormatException>();
        await Assert.That(() => ClientKey.Import("not a key")).Throws<FormatException>();
        await Assert.That(() => ClientKey.Import("{ nope")).Throws<FormatException>();
        await Assert.That(() => ClientKey.Import("""{"kty":"oct","k":"AQAB"}""")).Throws<FormatException>();
        await Assert
            .That(() => ClientKey.Import("""{"kty":"EC","crv":"P-384","x":"AQAB","y":"AQAB"}"""))
            .Throws<FormatException>();
        await Assert
            .That(() => ClientKey.Import("""{"kty":"EC","crv":"P-256","x":"AQAB"}"""))
            .Throws<FormatException>();
        await Assert.That(() => ClientKey.Import(rsaPrivateJwk)).Throws<FormatException>();
    }

    [Test]
    public async Task RsaJsonWebKey_WithAPaddedModulus_IsRefused()
    {
        // a 1024-bit key padded to 2048 bits with zero bytes would pass a check of the byte length
        using var rsa1024 = RSA.Create(1024);
        var parameters = rsa1024.ExportParameters(includePrivateParameters: false);
        var padded = new byte[256];
        parameters.Modulus!.CopyTo(padded, 256 - parameters.Modulus.Length);

        await Assert
            .That(() => ClientKey.Import($$"""{"kty":"RSA","n":"{{Encode(padded)}}","e":"AQAB"}"""))
            .Throws<FormatException>()
            .WithMessageContaining("leading zero");
    }

    [Test]
    [Arguments("AQ")] // 1
    [Arguments("Ag")] // 2
    [Arguments("AQAA")] // 65536
    public async Task RsaJsonWebKey_WithAnInvalidExponent_IsRefused(string exponent)
    {
        using var rsa = RSA.Create(2048);
        var modulus = Encode(rsa.ExportParameters(includePrivateParameters: false).Modulus!);

        await Assert
            .That(() => ClientKey.Import($$"""{"kty":"RSA","n":"{{modulus}}","e":"{{exponent}}"}"""))
            .Throws<FormatException>()
            .WithMessageContaining("exponent");
    }

    [Test]
    public async Task EcParametersBlock_BeforeTheKey_IsSkipped()
    {
        // what `openssl ecparam -name prime256v1 -genkey` writes without -noout
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pem =
            "-----BEGIN EC PARAMETERS-----\nBggqhkjOPQMBBw==\n-----END EC PARAMETERS-----\n"
            + ecdsa.ExportECPrivateKeyPem();

        using var key = ClientKey.ImportPem(pem);

        await Assert.That(key.HasPrivateKey).IsTrue();
        await Assert.That(key.ExportPublicKeyPem()).IsEqualTo(ecdsa.ExportSubjectPublicKeyInfoPem());
        await Assert
            .That(() =>
                ClientKey.ImportPem("-----BEGIN EC PARAMETERS-----\nBggqhkjOPQMBBw==\n-----END EC PARAMETERS-----")
            )
            .Throws<FormatException>()
            .WithMessageContaining("no key");
    }

    private static string Encode(byte[] bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);
}
