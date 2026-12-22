using Credible.Shared.Models.Secrets;

namespace Credible.Shared.Models.Folders;

/// <summary>
/// When a secret's value for an environment expires.
/// </summary>
/// <param name="EnvironmentName">The environment's name, or null for the default value.</param>
/// <param name="Expiry">When the value expires.</param>
public sealed record EnvironmentExpiry(string? EnvironmentName, SecretExpiry Expiry);
