using Credible.Shared.Transport;

namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Updates a secret. The files of a file secret are uploaded as multipart parts named by <see cref="SecretFileParts"/>;
/// a file that isn't uploaded again is kept.
/// </summary>
/// <param name="Uid">The secret.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Value">The default value of a value secret, or null for none; always null for a file secret.</param>
/// <param name="Overrides">All the values overridden per environment: environments that aren't listed lose their
/// override. Null keeps the overrides as they are.</param>
public sealed record UpdateSecretRequest(
    Guid Uid,
    string Name,
    [property: Sensitive] string? Value,
    IEnumerable<SecretValueOverride>? Overrides = null
) : IFileUploadRequest
{
    /// <summary>
    /// When the default value expires, or null if it doesn't.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    public object? Files { get; set; }
}
