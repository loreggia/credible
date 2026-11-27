namespace Credible.Shared.Models.Environments;

/// <summary>
/// An environment, e.g. <c>staging</c>, that secret values can be overridden for.
/// </summary>
/// <param name="Uid">The environment's uid.</param>
/// <param name="Name">The environment's name, unique ignoring case; see <see cref="EnvironmentNames"/>.</param>
/// <param name="Description">An optional description.</param>
/// <param name="SortOrder">Where the environment is listed; lower comes first, ties are sorted by name.</param>
public sealed record EnvironmentListItem(Guid Uid, string Name, string? Description, int SortOrder);
