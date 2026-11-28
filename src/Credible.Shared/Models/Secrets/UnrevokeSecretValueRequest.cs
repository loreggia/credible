namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Undoes the revocation of a secret's default value or of one override, so it can be read again.
/// </summary>
/// <param name="SecretUid">The secret.</param>
/// <param name="Environment">The environment of the override, by name; null for the default value.</param>
public sealed record UnrevokeSecretValueRequest(Guid SecretUid, string? Environment = null);
