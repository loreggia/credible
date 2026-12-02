using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace Credible.Shared.Transport;

/// <summary>
/// The crypto of <see cref="TransportProtocol"/> in .NET, for the server and the CLI. The admin UI does the same with
/// WebCrypto, since .NET in the browser has neither ECDH nor AES-GCM.
/// </summary>
[UnsupportedOSPlatform("browser")]
public static class TransportCrypto
{
    /// <summary>
    /// Creates an ephemeral key pair for a handshake.
    /// </summary>
    public static ECDiffieHellman CreateKeyPair() => ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

    /// <summary>
    /// Exports a public key as an uncompressed point (<see cref="TransportProtocol.PublicKeySize"/> bytes).
    /// </summary>
    /// <param name="key">The key.</param>
    public static byte[] ExportPublicKey(ECDiffieHellman key)
    {
        var parameters = key.ExportParameters(includePrivateParameters: false);
        return [0x04, .. parameters.Q.X!, .. parameters.Q.Y!];
    }

    /// <summary>
    /// Derives the session key.
    /// </summary>
    /// <param name="ownKey">This side's key pair.</param>
    /// <param name="otherPublicKey">The other side's public key, an uncompressed point.</param>
    /// <param name="clientPublicKey">The client's public key (this side's or the other's).</param>
    /// <param name="serverPublicKey">The server's public key (this side's or the other's).</param>
    /// <returns>The session key.</returns>
    /// <exception cref="CryptographicException"><paramref name="otherPublicKey"/> isn't a valid P-256 point.</exception>
    public static byte[] DeriveSessionKey(
        ECDiffieHellman ownKey,
        ReadOnlySpan<byte> otherPublicKey,
        ReadOnlySpan<byte> clientPublicKey,
        ReadOnlySpan<byte> serverPublicKey
    )
    {
        if (otherPublicKey.Length != TransportProtocol.PublicKeySize || otherPublicKey[0] != 0x04)
        {
            throw new CryptographicException("The public key isn't an uncompressed P-256 point.");
        }

        byte[] secret;
        try
        {
            using var other = ECDiffieHellman.Create(
                new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    Q = new ECPoint { X = otherPublicKey[1..33].ToArray(), Y = otherPublicKey[33..].ToArray() },
                }
            );
            secret = ownKey.DeriveRawSecretAgreement(other.PublicKey);
        }
        catch (Exception ex) when (ex is PlatformNotSupportedException or ArgumentException)
        {
            // e.g. a point that isn't on the curve, depending on the platform
            throw new CryptographicException("The public key isn't a valid P-256 point.", ex);
        }

        var key = new byte[TransportProtocol.KeySize];
        HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            secret,
            key,
            TransportProtocol.Salt(clientPublicKey, serverPublicKey),
            TransportProtocol.KeyInfo
        );
        CryptographicOperations.ZeroMemory(secret);
        return key;
    }

    /// <summary>
    /// Seals a value: <c>nonce | ciphertext | tag</c>.
    /// </summary>
    /// <param name="key">The session key.</param>
    /// <param name="plaintext">The value.</param>
    /// <param name="direction">Which way it travels.</param>
    /// <returns>The sealed value.</returns>
    public static byte[] Seal(byte[] key, ReadOnlySpan<byte> plaintext, TransportDirection direction)
    {
        var sealedValue = new byte[TransportProtocol.Overhead + plaintext.Length];
        var nonce = sealedValue.AsSpan(0, TransportProtocol.NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(key, TransportProtocol.TagSize);
        aes.Encrypt(
            nonce,
            plaintext,
            sealedValue.AsSpan(TransportProtocol.NonceSize, plaintext.Length),
            sealedValue.AsSpan(TransportProtocol.NonceSize + plaintext.Length),
            TransportProtocol.AssociatedData(direction)
        );
        return sealedValue;
    }

    /// <summary>
    /// Opens a value sealed by <see cref="Seal"/> (or the admin UI).
    /// </summary>
    /// <param name="key">The session key.</param>
    /// <param name="sealedValue">The sealed value.</param>
    /// <param name="direction">Which way it travelled.</param>
    /// <returns>The value.</returns>
    /// <exception cref="CryptographicException">The value was changed, or sealed with another key or
    /// direction.</exception>
    public static byte[] Open(byte[] key, ReadOnlySpan<byte> sealedValue, TransportDirection direction)
    {
        if (sealedValue.Length < TransportProtocol.Overhead)
        {
            throw new CryptographicException("The sealed value is invalid.");
        }

        var length = sealedValue.Length - TransportProtocol.Overhead;
        var plaintext = new byte[length];
        using var aes = new AesGcm(key, TransportProtocol.TagSize);
        aes.Decrypt(
            sealedValue[..TransportProtocol.NonceSize],
            sealedValue.Slice(TransportProtocol.NonceSize, length),
            sealedValue[(TransportProtocol.NonceSize + length)..],
            plaintext,
            TransportProtocol.AssociatedData(direction)
        );
        return plaintext;
    }
}
