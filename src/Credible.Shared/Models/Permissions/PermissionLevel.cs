namespace Credible.Shared.Models.Permissions;

/// <summary>
/// An access level. Levels from several sources (roles, groups, parent folders) are combined by taking the highest, so
/// <see cref="None"/> grants nothing and doesn't take away access granted elsewhere.
/// </summary>
public enum PermissionLevel
{
    None = 0,
    Read = 1,
    Write = 2,
}
