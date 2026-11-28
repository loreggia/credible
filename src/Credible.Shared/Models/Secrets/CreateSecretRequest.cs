namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Creates a secret.
/// </summary>
/// <param name="FolderUid">The folder.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Value">The default value, or null for none.</param>
/// <param name="Overrides">The values overridden per environment.</param>
public sealed record CreateSecretRequest(
    Guid FolderUid,
    string Name,
    string? Value,
    IEnumerable<SecretValueOverride>? Overrides = null
) : IFileUploadRequest
{
    public object? Files { get; set; }
}
