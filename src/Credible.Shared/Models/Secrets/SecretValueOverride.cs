using Credible.Shared.Transport;

namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The value of a secret for one environment, replacing the default value there.
/// </summary>
/// <param name="EnvironmentUid">The environment.</param>
/// <param name="Value">The value for the environment.</param>
/// <param name="ExpiresAt">When the value for the environment expires, or null if it doesn't.</param>
public sealed record SecretValueOverride(
    Guid EnvironmentUid,
    [property: Sensitive] string? Value,
    DateTimeOffset? ExpiresAt = null
);
