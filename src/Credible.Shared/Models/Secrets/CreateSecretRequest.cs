using Credible.Shared.Transport;

namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Creates a secret. The files of a file secret are uploaded as multipart parts named by <see cref="SecretFileParts"/>.
/// </summary>
/// <param name="FolderUid">The folder.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Value">The default value of a value secret, or null for none; always null for a file secret.</param>
/// <param name="Overrides">The values overridden per environment. Those of a file secret have no value: their file
/// is uploaded.</param>
/// <param name="Kind">Whether the secret holds a value or a file.</param>
public sealed record CreateSecretRequest(
    Guid FolderUid,
    string Name,
    [property: Sensitive] string? Value,
    IEnumerable<SecretValueOverride>? Overrides = null,
    SecretKind Kind = SecretKind.Value
) : IFileUploadRequest
{
    /// <summary>
    /// When the default value expires, or null if it doesn't.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    public object? Files { get; set; }
}
