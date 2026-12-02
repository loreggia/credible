using Credible.Shared.Transport;

namespace Credible.Shared.Models.Secrets;

/// <summary>
/// A secret with its values.
/// </summary>
/// <param name="Uid">The secret's uid.</param>
/// <param name="FolderUid">The folder.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Kind">Whether the secret holds a value or a file.</param>
/// <param name="Value">The default value of a value secret, or null for none.</param>
/// <param name="File">The default file of a file secret, or null for none.</param>
/// <param name="Overrides">The values overridden per environment, in the environments' order.</param>
public sealed record GetSecretResponse(
    Guid Uid,
    Guid FolderUid,
    string Name,
    SecretKind Kind,
    [property: Sensitive] string? Value,
    SecretFileInfo? File,
    IReadOnlyList<SecretEnvironmentValue> Overrides
)
{
    /// <summary>
    /// The number of the default value's version, or null if there's no default value.
    /// </summary>
    public int? Version { get; init; }

    /// <summary>
    /// The default value's revocation, or null if it isn't revoked.
    /// </summary>
    public SecretRevocation? Revocation { get; init; }

    /// <summary>
    /// When the default value expires, or null if it doesn't.
    /// </summary>
    public SecretExpiry? Expiry { get; init; }
}

/// <summary>
/// A value overridden for an environment.
/// </summary>
/// <param name="EnvironmentUid">The environment's uid.</param>
/// <param name="EnvironmentName">The environment's name.</param>
/// <param name="Value">The value for the environment, for a value secret.</param>
/// <param name="File">The file for the environment, for a file secret.</param>
public sealed record SecretEnvironmentValue(
    Guid EnvironmentUid,
    string EnvironmentName,
    [property: Sensitive] string? Value,
    SecretFileInfo? File = null
)
{
    /// <summary>
    /// The number of the value's version.
    /// </summary>
    public int Version { get; init; }

    /// <summary>
    /// The value's revocation, or null if it isn't revoked.
    /// </summary>
    public SecretRevocation? Revocation { get; init; }

    /// <summary>
    /// When the value expires, or null if it doesn't.
    /// </summary>
    public SecretExpiry? Expiry { get; init; }
}
