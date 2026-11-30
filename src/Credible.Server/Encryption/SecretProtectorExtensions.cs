using System.Text;

namespace Credible.Server.Encryption;

/// <summary>
/// Protects text: an encrypted text is stored base64 encoded.
/// </summary>
public static class SecretProtectorExtensions
{
    /// <summary>
    /// Encrypts a text, or returns it as it is if encryption isn't configured.
    /// </summary>
    /// <param name="protector">The protector.</param>
    /// <param name="plaintext">The text.</param>
    /// <param name="purpose">What the text is, see <see cref="ISecretProtector.Protect"/>.</param>
    /// <returns>The data key's id (null if not encrypted) and the text to store.</returns>
    public static (long? KeyId, string Value) ProtectText(
        this ISecretProtector protector,
        string plaintext,
        string purpose
    )
    {
        var (keyId, data) = protector.Protect(Encoding.UTF8.GetBytes(plaintext), purpose);
        return keyId == null ? (null, plaintext) : (keyId, Convert.ToBase64String(data));
    }

    /// <summary>
    /// Decrypts a text from <see cref="ProtectText"/>.
    /// </summary>
    /// <param name="protector">The protector.</param>
    /// <param name="keyId">The data key's id stored with the text; null if it isn't encrypted.</param>
    /// <param name="value">The stored text, or null.</param>
    /// <param name="purpose">The purpose it was encrypted for.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The text, or null for null.</returns>
    public static async ValueTask<string?> UnprotectTextAsync(
        this ISecretProtector protector,
        long? keyId,
        string? value,
        string purpose,
        CancellationToken cancellationToken = default
    )
    {
        if (value == null || keyId == null)
        {
            return value;
        }

        var data = await protector.UnprotectAsync(keyId, Convert.FromBase64String(value), purpose, cancellationToken);
        return Encoding.UTF8.GetString(data);
    }

    /// <summary>
    /// Decrypts bytes from <see cref="ISecretProtector.Protect"/>, allowing null.
    /// </summary>
    /// <param name="protector">The protector.</param>
    /// <param name="keyId">The data key's id stored with the bytes; null if they aren't encrypted.</param>
    /// <param name="data">The stored bytes, or null.</param>
    /// <param name="purpose">The purpose they were encrypted for.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The bytes, or null for null.</returns>
    public static async ValueTask<byte[]?> UnprotectNullableAsync(
        this ISecretProtector protector,
        long? keyId,
        byte[]? data,
        string purpose,
        CancellationToken cancellationToken = default
    ) => data == null ? null : await protector.UnprotectAsync(keyId, data, purpose, cancellationToken);
}

/// <summary>
/// The purposes of the encrypted values (see <see cref="ISecretProtector.Protect"/>).
/// </summary>
public static class ProtectionPurposes
{
    /// <summary>
    /// The text of a secret value or version, bound to its secret and environment, so it can't be copied to another
    /// secret or environment (e.g. one the reader may read) by someone who can write to the database.
    /// </summary>
    /// <param name="secretUid">The secret's uid.</param>
    /// <param name="environmentUid">The environment's uid, or null for the default value.</param>
    public static string SecretValue(Guid secretUid, Guid? environmentUid) =>
        $"SecretValue.Value:{secretUid:N}:{Environment(environmentUid)}";

    /// <summary>
    /// The file of a secret value or version, bound like <see cref="SecretValue"/>.
    /// </summary>
    /// <param name="secretUid">The secret's uid.</param>
    /// <param name="environmentUid">The environment's uid, or null for the default value.</param>
    public static string SecretFile(Guid secretUid, Guid? environmentUid) =>
        $"SecretValue.Content:{secretUid:N}:{Environment(environmentUid)}";

    /// <summary>
    /// The PFX of a generated token certificate.
    /// </summary>
    public const string TokenCertificate = "TokenCertificate.Data";

    private static string Environment(Guid? uid) => uid?.ToString("N") ?? "default";

    /// <summary>
    /// The value of a sensitive runtime setting, bound to its key.
    /// </summary>
    /// <param name="key">The setting's key, in any case.</param>
    public static string Setting(string key) => "Setting.SensitiveValue:" + key.ToUpperInvariant();
}
