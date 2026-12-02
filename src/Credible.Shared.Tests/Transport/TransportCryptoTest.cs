using System.Security.Cryptography;
using Credible.Shared.Transport;

namespace Credible.Shared.Tests.Transport;

public class TransportCryptoTest
{
    // fixed P-256 private keys, so the derivation can be checked against another implementation (e.g. the UI's)
    private const string ClientPrivateKey = "c9afa9d845ba75166b5c215767b1d6934e50c3db36e89b127b8a622b120f6721";
    private const string ServerPrivateKey = "519b423d715f8b581f4fa8ee59f4771a5b44c8130b4e3eacca54a56dda72b464";

    [Test]
    public async Task BothSides_DeriveTheSameKey()
    {
        using var client = TransportCrypto.CreateKeyPair();
        using var server = TransportCrypto.CreateKeyPair();
        var clientPublic = TransportCrypto.ExportPublicKey(client);
        var serverPublic = TransportCrypto.ExportPublicKey(server);

        var clientKey = TransportCrypto.DeriveSessionKey(client, serverPublic, clientPublic, serverPublic);
        var serverKey = TransportCrypto.DeriveSessionKey(server, clientPublic, clientPublic, serverPublic);

        await Assert.That(clientPublic.Length).IsEqualTo(TransportProtocol.PublicKeySize);
        await Assert.That(clientKey.Length).IsEqualTo(TransportProtocol.KeySize);
        await Assert.That(clientKey).IsEquivalentTo(serverKey);
    }

    [Test]
    public async Task FixedKeys_DeriveAKnownKey()
    {
        using var client = FromPrivateKey(ClientPrivateKey);
        using var server = FromPrivateKey(ServerPrivateKey);
        var clientPublic = TransportCrypto.ExportPublicKey(client);
        var serverPublic = TransportCrypto.ExportPublicKey(server);

        var key = TransportCrypto.DeriveSessionKey(client, serverPublic, clientPublic, serverPublic);

        // ECDH x-coordinate, then HKDF-SHA256 with both public keys as salt and "Credible transport v1" as info
        var secret = server.DeriveRawSecretAgreement(client.PublicKey);
        var expected = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            secret,
            32,
            [.. clientPublic, .. serverPublic],
            "Credible transport v1"u8.ToArray()
        );
        await Assert.That(key).IsEquivalentTo(expected);
    }

    [Test]
    public async Task Open_ReturnsTheSealedValue()
    {
        var key = RandomNumberGenerator.GetBytes(32);

        var sealedValue = TransportCrypto.Seal(key, "secret"u8, TransportDirection.Response);

        await Assert.That(sealedValue.Length).IsEqualTo(6 + TransportProtocol.Overhead);
        await Assert
            .That(TransportCrypto.Open(key, sealedValue, TransportDirection.Response))
            .IsEquivalentTo("secret"u8.ToArray());
    }

    [Test]
    public async Task Open_AChangedValue_OrAnotherDirectionOrKey_Throws()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var sealedValue = TransportCrypto.Seal(key, "secret"u8, TransportDirection.Response);
        var changed = sealedValue.ToArray();
        changed[^1] ^= 1;

        await Assert
            .That(() => TransportCrypto.Open(key, changed, TransportDirection.Response))
            .Throws<CryptographicException>();
        await Assert
            .That(() => TransportCrypto.Open(key, sealedValue, TransportDirection.Request))
            .Throws<CryptographicException>();
        await Assert
            .That(() =>
                TransportCrypto.Open(RandomNumberGenerator.GetBytes(32), sealedValue, TransportDirection.Response)
            )
            .Throws<CryptographicException>();
        await Assert
            .That(() => TransportCrypto.Open(key, new byte[10], TransportDirection.Response))
            .Throws<CryptographicException>();
    }

    [Test]
    public async Task DeriveSessionKey_WithAnInvalidPublicKey_Throws()
    {
        using var client = TransportCrypto.CreateKeyPair();
        var invalid = new byte[TransportProtocol.PublicKeySize];
        invalid[0] = 0x04;

        await Assert
            .That(() => TransportCrypto.DeriveSessionKey(client, invalid, invalid, invalid))
            .Throws<CryptographicException>();
        await Assert
            .That(() => TransportCrypto.DeriveSessionKey(client, new byte[10], invalid, invalid))
            .Throws<CryptographicException>();
    }

    private static ECDiffieHellman FromPrivateKey(string hex)
    {
        var key = ECDiffieHellman.Create(
            new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = Convert.FromHexString(hex) }
        );
        return key;
    }
}
