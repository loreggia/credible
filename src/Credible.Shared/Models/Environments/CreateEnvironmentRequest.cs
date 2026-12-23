namespace Credible.Shared.Models.Environments;

/// <summary>
/// Creates an environment, after the existing ones.
/// </summary>
/// <param name="Name">The environment's name, unique ignoring case; see <see cref="EnvironmentNames"/>.</param>
/// <param name="Description">An optional description.</param>
public sealed record CreateEnvironmentRequest(string Name, string? Description);
