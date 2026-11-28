namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Makes a version of a secret's value the current value again, as a new version.
/// </summary>
/// <param name="SecretUid">The secret.</param>
/// <param name="Version">The version to restore.</param>
/// <param name="Environment">The environment's name: a version of its override if it has any versions, else of the
/// default value. Null for the default value.</param>
public sealed record RestoreSecretVersionRequest(Guid SecretUid, int Version, string? Environment = null);
