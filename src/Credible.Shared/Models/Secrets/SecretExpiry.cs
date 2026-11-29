namespace Credible.Shared.Models.Secrets;

/// <summary>
/// When a secret's value expires. An expired value is still served unless the server blocks expired values.
/// </summary>
/// <param name="ExpiresAt">When the value expires.</param>
/// <param name="IsExpired">Whether it has expired.</param>
/// <param name="IsExpiring">Whether it expires within the server's warning window and hasn't expired yet.</param>
public sealed record SecretExpiry(DateTimeOffset ExpiresAt, bool IsExpired, bool IsExpiring);
