namespace Credible.Server.Encryption;

/// <summary>
/// A key-encryption key (KEK), kept outside the database, that wraps the data keys stored in it.
/// </summary>
public interface IKeyEncryptionKey
{
    /// <summary>
    /// Identifies the KEK without revealing it, e.g. <c>certificate:&lt;SHA-256 thumbprint&gt;</c>; stored with each
    /// data key it wraps, so the right KEK is used to unwrap it.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Encrypts a data key.
    /// </summary>
    /// <param name="key">The data key.</param>
    /// <returns>The wrapped key.</returns>
    byte[] Wrap(byte[] key);

    /// <summary>
    /// Decrypts a data key wrapped by <see cref="Wrap"/>.
    /// </summary>
    /// <param name="wrappedKey">The wrapped key.</param>
    /// <returns>The data key.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The key wasn't wrapped with this KEK or
    /// was changed.</exception>
    byte[] Unwrap(byte[] wrappedKey);
}
