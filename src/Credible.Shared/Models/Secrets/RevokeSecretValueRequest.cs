namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Revokes the current value of a secret's default value or of one override, e.g. because it leaked. Reading it fails
/// until a new value is set or the revocation is undone; the other environments' values aren't affected.
/// </summary>
/// <param name="SecretUid">The secret.</param>
/// <param name="Environment">The environment of the override to revoke, by name; null for the default value.</param>
/// <param name="Reason">Why it's revoked, shown with the value.</param>
public sealed record RevokeSecretValueRequest(Guid SecretUid, string? Environment = null, string? Reason = null);
