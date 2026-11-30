using System.Security.Cryptography;

namespace Credible.Server.Encryption;

/// <summary>
/// AES-256-GCM with a random nonce, in the format <c>version (1 byte) | nonce (12) | ciphertext | tag (16)</c>.
/// The version byte leaves room for other algorithms later.
/// </summary>
public static class AeadEnvelope
{
    /// <summary>
    /// The bytes an envelope adds to the plaintext.
    /// </summary>
    public const int Overhead = 1 + NonceSize + TagSize;

    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const byte Version1 = 1;

    /// <summary>
    /// Encrypts <paramref name="plaintext"/>.
    /// </summary>
    /// <param name="key">The 256-bit key.</param>
    /// <param name="plaintext">The data.</param>
    /// <param name="associatedData">Data that isn't encrypted but must be the same to decrypt, e.g. what the data is
    /// for, so that it can't be moved somewhere else.</param>
    /// <returns>The envelope.</returns>
    public static byte[] Seal(byte[] key, ReadOnlySpan<byte> plaintext, ReadOnlySpan<byte> associatedData)
    {
        var envelope = new byte[Overhead + plaintext.Length];
        envelope[0] = Version1;
        var nonce = envelope.AsSpan(1, NonceSize);
        var ciphertext = envelope.AsSpan(1 + NonceSize, plaintext.Length);
        var tag = envelope.AsSpan(1 + NonceSize + plaintext.Length, TagSize);

        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag, associatedData);
        return envelope;
    }

    /// <summary>
    /// Decrypts an envelope from <see cref="Seal"/>.
    /// </summary>
    /// <param name="key">The 256-bit key.</param>
    /// <param name="envelope">The envelope.</param>
    /// <param name="associatedData">The associated data it was sealed with.</param>
    /// <returns>The data.</returns>
    /// <exception cref="CryptographicException">The envelope is invalid, was changed or sealed with another key or
    /// associated data.</exception>
    public static byte[] Open(byte[] key, ReadOnlySpan<byte> envelope, ReadOnlySpan<byte> associatedData)
    {
        if (envelope.Length < Overhead || envelope[0] != Version1)
        {
            throw new CryptographicException("The encrypted data is invalid.");
        }

        var length = envelope.Length - Overhead;
        var plaintext = new byte[length];
        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(
            envelope.Slice(1, NonceSize),
            envelope.Slice(1 + NonceSize, length),
            envelope.Slice(1 + NonceSize + length, TagSize),
            plaintext,
            associatedData
        );
        return plaintext;
    }
}
