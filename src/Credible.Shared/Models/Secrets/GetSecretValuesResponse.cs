using Credible.Shared.Transport;

namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The values of <see cref="GetSecretValuesRequest"/>, one item for each requested secret, in the same order.
/// </summary>
/// <param name="Items">The values or errors.</param>
public record GetSecretValuesResponse(IReadOnlyList<SecretValueItem> Items);

/// <summary>
/// The value of one secret of <see cref="GetSecretValuesRequest"/>, or why it can't be read.
/// </summary>
/// <param name="Path">The path as it was requested.</param>
/// <param name="Value">The value; null for a file secret or with an error.</param>
/// <param name="Error">Why the value can't be read, or null.</param>
/// <param name="Message">The error's description, or null.</param>
public record SecretValueItem(
    string Path,
    [property: Sensitive] string? Value,
    SecretValueError? Error = null,
    string? Message = null
)
{
    /// <summary>
    /// Whether the secret holds a value or a file; a file is downloaded from <c>Secrets/File/{uid}</c>.
    /// </summary>
    public SecretKind Kind { get; init; } = SecretKind.Value;

    /// <summary>
    /// The secret's uid, or null with an error.
    /// </summary>
    public Guid? Uid { get; init; }

    /// <summary>
    /// The number of the value's version.
    /// </summary>
    public int Version { get; init; }

    /// <summary>
    /// When the value expires, or null if it doesn't.
    /// </summary>
    public SecretExpiry? Expiry { get; init; }
}

/// <summary>
/// Why a secret of <see cref="GetSecretValuesRequest"/> can't be read.
/// </summary>
public enum SecretValueError
{
    /// <summary>
    /// The secret or its folder doesn't exist, or it has no value (for the environment).
    /// </summary>
    NotFound,

    /// <summary>
    /// No permission to read the secret (for the environment).
    /// </summary>
    Forbidden,

    /// <summary>
    /// The value is revoked, or it has expired and expired values are refused.
    /// </summary>
    Gone,

    /// <summary>
    /// The path or version isn't valid.
    /// </summary>
    Invalid,
}
