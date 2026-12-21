namespace Credible.Shared.Models.Secrets;

/// <summary>
/// A secret value that has expired or expires within the server's warning window.
/// </summary>
/// <param name="SecretUid">The secret's uid.</param>
/// <param name="FolderUid">The secret's folder.</param>
/// <param name="Path">The secret's path, its folder's path and its name.</param>
/// <param name="Environment">The environment of the override that expires, or null for the default value.</param>
/// <param name="Expiry">When it expires.</param>
/// <param name="Kind">Whether the secret is a value or a file.</param>
public sealed record ExpiringSecretListItem(
    Guid SecretUid,
    Guid FolderUid,
    string Path,
    string? Environment,
    SecretExpiry Expiry,
    SecretKind Kind
);
