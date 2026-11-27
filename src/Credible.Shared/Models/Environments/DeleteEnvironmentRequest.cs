namespace Credible.Shared.Models.Environments;

/// <summary>
/// Deletes an environment.
/// </summary>
/// <param name="Uid">The environment's uid.</param>
/// <param name="Force">Also deletes the secret values overridden for the environment; without it, an environment that
/// still has overrides can't be deleted.</param>
public sealed record DeleteEnvironmentRequest(Guid Uid, bool Force = false);
