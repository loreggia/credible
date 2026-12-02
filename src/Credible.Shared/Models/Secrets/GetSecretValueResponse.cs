using Credible.Shared.Transport;

namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The value of a secret for an environment.
/// </summary>
/// <param name="Uid">The secret's uid.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Value">The value of a value secret; null for a file secret.</param>
/// <param name="Source">Whether the value is the default or overridden for the environment.</param>
/// <param name="Kind">Whether the secret holds a value or a file.</param>
/// <param name="File">The file of a file secret, which is downloaded from <c>Secrets/File/{uid}</c>.</param>
public record GetSecretValueResponse(
    Guid Uid,
    string Name,
    [property: Sensitive] string? Value,
    SecretValueSource Source = SecretValueSource.Default,
    SecretKind Kind = SecretKind.Value,
    SecretFileInfo? File = null
)
{
    /// <summary>
    /// The number of the value's version.
    /// </summary>
    public int Version { get; init; }

    /// <summary>
    /// When the value expires, or null if it doesn't.
    /// </summary>
    public SecretExpiry? Expiry { get; init; }
}
