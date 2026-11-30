namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// The stored text or file of a secret value or version, encrypted with the data key <see cref="KeyId"/> if it's set
/// (see <see cref="Encryption.ISecretProtector"/>).
/// </summary>
public interface ISecretValueData
{
    /// <summary>
    /// The file of a file secret, encrypted if <see cref="KeyId"/> is set.
    /// </summary>
    byte[]? Content { get; set; }

    /// <summary>
    /// The data key that encrypts <see cref="Value"/> or <see cref="Content"/>, or null if they aren't encrypted.
    /// </summary>
    long? KeyId { get; set; }

    /// <summary>
    /// The size of the file in bytes, before it's encrypted; null for a text value.
    /// </summary>
    long? Size { get; set; }

    /// <summary>
    /// The text of a value secret, encrypted (and base64 encoded) if <see cref="KeyId"/> is set.
    /// </summary>
    string? Value { get; set; }
}
