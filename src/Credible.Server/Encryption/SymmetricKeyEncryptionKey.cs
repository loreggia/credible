using System.Security.Cryptography;

namespace Credible.Server.Encryption;

/// <summary>
/// A KEK from a configured 256-bit key: data keys are wrapped with AES-256-GCM.
/// </summary>
public sealed class SymmetricKeyEncryptionKey : IKeyEncryptionKey
{
    /// <summary>
    /// The length of the key, in bytes.
    /// </summary>
    public const int KeySize = 32;

    private static readonly byte[] IdLabel = "Credible key-encryption key id"u8.ToArray();
    private static readonly byte[] WrapAad = "Credible data key"u8.ToArray();

    private readonly byte[] _key;

    /// <summary>
    /// Creates the KEK.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <exception cref="ArgumentException">The key isn't 256 bits long.</exception>
    public SymmetricKeyEncryptionKey(byte[] key)
    {
        if (key.Length != KeySize)
        {
            throw new ArgumentException($"The key must be {KeySize * 8} bits long.", nameof(key));
        }

        _key = key;

        // a MAC rather than a plain hash of the key, so the id says nothing about the key
        Id = "key:" + Convert.ToHexStringLower(HMACSHA256.HashData(key, IdLabel))[..32];
    }

    public string Id { get; }

    /// <summary>
    /// Parses a base64 encoded key.
    /// </summary>
    /// <param name="value">The key, base64 encoded.</param>
    /// <returns>The KEK, or null if <paramref name="value"/> isn't a base64 encoded 256-bit key.</returns>
    public static SymmetricKeyEncryptionKey? Parse(string value)
    {
        var bytes = new byte[KeySize + 1];
        return Convert.TryFromBase64String(value.Trim(), bytes, out var length) && length == KeySize
            ? new SymmetricKeyEncryptionKey(bytes[..KeySize])
            : null;
    }

    public byte[] Wrap(byte[] key) => AeadEnvelope.Seal(_key, key, WrapAad);

    public byte[] Unwrap(byte[] wrappedKey) => AeadEnvelope.Open(_key, wrappedKey, WrapAad);
}
