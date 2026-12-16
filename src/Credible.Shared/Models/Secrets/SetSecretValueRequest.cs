using Credible.Shared.Transport;

namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Sets one value of a secret by its path: the default value, or the override of one environment. The other values
/// stay as they are. A secret that doesn't exist is created (unless <see cref="Create"/> is false); a value that's set
/// is a new version, which replaces a revoked one. The file of a file secret is uploaded as a multipart part (see
/// <see cref="SecretFileParts.Default"/>).
/// </summary>
/// <param name="Path">The secret's path, e.g. <c>Apps/Web/Db</c>.</param>
/// <param name="Value">The value of a value secret; null for a file secret.</param>
/// <param name="Environment">The environment whose override is set, by name; null for the default value.</param>
/// <param name="Kind">Whether the secret holds a value or a file: the kind of a new secret (by default a file secret
/// if a file is uploaded), and checked against an existing one.</param>
/// <param name="Create">Whether a secret that doesn't exist is created.</param>
/// <param name="CreateFolders">Whether the folders of the path that don't exist are created.</param>
public sealed record SetSecretValueRequest(
    string Path,
    [property: Sensitive] string? Value,
    string? Environment = null,
    SecretKind? Kind = null,
    bool Create = true,
    bool CreateFolders = false
) : IFileUploadRequest
{
    /// <summary>
    /// When the value expires, or null if it doesn't.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    public object? Files { get; set; }
}
