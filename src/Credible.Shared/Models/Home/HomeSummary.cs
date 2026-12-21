namespace Credible.Shared.Models.Home;

/// <summary>
/// The counts the home page shows. A count is <c>null</c> if the caller may not read its area.
/// </summary>
/// <param name="Secrets">The secrets in the folders the caller may read.</param>
/// <param name="Folders">The folders the caller may access.</param>
/// <param name="Transforms">The transforms in the folders the caller may read.</param>
/// <param name="Environments">The environments.</param>
/// <param name="Clients">The clients, without the server's own.</param>
/// <param name="Users">The users.</param>
/// <param name="UserGroups">The user groups.</param>
public record HomeSummary(
    long Secrets,
    long Folders,
    long Transforms,
    long Environments,
    long? Clients,
    long? Users,
    long? UserGroups
);
