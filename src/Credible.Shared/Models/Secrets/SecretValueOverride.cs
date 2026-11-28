namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The value of a secret for one environment, replacing the default value there.
/// </summary>
/// <param name="EnvironmentUid">The environment.</param>
/// <param name="Value">The value for the environment.</param>
public sealed record SecretValueOverride(Guid EnvironmentUid, string? Value);
