namespace Credible.Shared.Models.Secrets;

/// <summary>
/// A version of a secret's value, without the value.
/// </summary>
/// <param name="Version">The version's number, counted per secret and environment.</param>
/// <param name="Created">When the version was set.</param>
/// <param name="Creator">Who set it.</param>
/// <param name="IsCurrent">Whether it's the current value.</param>
/// <param name="File">The file of a file secret's version, without its content.</param>
public sealed record SecretVersionListItem(
    int Version,
    DateTimeOffset Created,
    string Creator,
    bool IsCurrent,
    SecretFileInfo? File = null
)
{
    /// <summary>
    /// The version's revocation, or null if it isn't revoked.
    /// </summary>
    public SecretRevocation? Revocation { get; init; }

    /// <summary>
    /// When the version expires, or null if it doesn't.
    /// </summary>
    public SecretExpiry? Expiry { get; init; }
}
