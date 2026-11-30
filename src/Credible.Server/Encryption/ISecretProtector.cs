namespace Credible.Server.Encryption;

/// <summary>
/// Encrypts sensitive values for storing them in the database, with the current data key (envelope encryption, see
/// <see cref="DataKeyRing"/>). A row stores the id of the data key with its encrypted values; a row without one holds
/// them unencrypted, because encryption isn't configured (or wasn't when the row was written by another instance;
/// <see cref="ExistingDataEncryptor"/> encrypts the older rows on startup).
/// </summary>
public interface ISecretProtector
{
    /// <summary>
    /// Whether values are encrypted, i.e. a KEK is configured.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Encrypts a value, or returns it as it is if encryption isn't configured.
    /// </summary>
    /// <param name="plaintext">The value.</param>
    /// <param name="purpose">What the value is, e.g. <see cref="ProtectionPurposes.TokenCertificate"/>; the same purpose
    /// is needed to decrypt it, so an encrypted value can't be copied somewhere else.</param>
    /// <returns>The data key's id (null if not encrypted) and the value to store.</returns>
    ProtectedData Protect(ReadOnlySpan<byte> plaintext, string purpose);

    /// <summary>
    /// Decrypts a value from <see cref="Protect"/>.
    /// </summary>
    /// <param name="keyId">The data key's id stored with the value; null if it isn't encrypted.</param>
    /// <param name="data">The stored value.</param>
    /// <param name="purpose">The purpose it was encrypted for.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The value.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">The value was changed or encrypted for
    /// another purpose.</exception>
    ValueTask<byte[]> UnprotectAsync(
        long? keyId,
        byte[] data,
        string purpose,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// A value as it's stored.
/// </summary>
/// <param name="KeyId">The id of the data key that encrypted it, or null if it isn't encrypted.</param>
/// <param name="Data">The encrypted value, or the value itself.</param>
public readonly record struct ProtectedData(long? KeyId, byte[] Data);
