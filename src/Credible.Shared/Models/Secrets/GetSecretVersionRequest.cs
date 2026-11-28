namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Reads a version of a secret's value. Reading a version is recorded in the audit log.
/// </summary>
/// <param name="SecretUid">The secret.</param>
/// <param name="Version">The version's number.</param>
/// <param name="Environment">The environment's name: a version of its override if it has any versions, else of the
/// default value. Null for the default value.</param>
public sealed record GetSecretVersionRequest(Guid SecretUid, int Version, string? Environment = null);
