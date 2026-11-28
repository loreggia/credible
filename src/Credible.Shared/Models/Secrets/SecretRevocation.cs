namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Why and when a secret's value was revoked.
/// </summary>
/// <param name="RevokedAt">When it was revoked.</param>
/// <param name="RevokedBy">Who revoked it.</param>
/// <param name="Reason">Why, if given.</param>
public sealed record SecretRevocation(DateTimeOffset RevokedAt, string RevokedBy, string? Reason = null);
