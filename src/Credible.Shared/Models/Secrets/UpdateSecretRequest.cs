namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Updates a secret.
/// </summary>
/// <param name="Uid">The secret.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Value">The default value, or null for none.</param>
/// <param name="DeletedFiles">The files to delete.</param>
/// <param name="Overrides">All the values overridden per environment: environments that aren't listed lose their
/// override. Null keeps the overrides as they are.</param>
public sealed record UpdateSecretRequest(
    Guid Uid,
    string Name,
    string? Value,
    IEnumerable<Guid>? DeletedFiles,
    IEnumerable<SecretValueOverride>? Overrides = null
) : IFileUploadRequest
{
    public object? Files { get; set; }
}
