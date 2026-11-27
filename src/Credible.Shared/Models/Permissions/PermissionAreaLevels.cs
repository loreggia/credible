namespace Credible.Shared.Models.Permissions;

/// <summary>
/// The levels that mean something for each <see cref="PermissionArea"/>.
/// </summary>
public static class PermissionAreaLevels
{
    private static readonly IReadOnlyList<PermissionLevel> ReadOnly = [PermissionLevel.Read];
    private static readonly IReadOnlyList<PermissionLevel> ReadWrite = [PermissionLevel.Read, PermissionLevel.Write];
    private static readonly IReadOnlyList<PermissionLevel> WriteOnly = [PermissionLevel.Write];

    /// <summary>
    /// Gets the levels a role can grant on an area, without <see cref="PermissionLevel.None"/>: the audit log can only
    /// be read, the folders area only controls creating root folders,
    /// and the environments area only controls changing environments.
    /// </summary>
    /// <param name="area">The area.</param>
    /// <returns>The levels, lowest first.</returns>
    public static IReadOnlyList<PermissionLevel> Get(PermissionArea area) =>
        area switch
        {
            PermissionArea.Audit => ReadOnly,
            PermissionArea.Folders or PermissionArea.Environments => WriteOnly,
            _ => ReadWrite,
        };

    /// <summary>
    /// Whether a role can grant a level on an area; <see cref="PermissionLevel.None"/> is always allowed.
    /// </summary>
    /// <param name="area">The area.</param>
    /// <param name="level">The level.</param>
    /// <returns><c>true</c> if the level means something for the area.</returns>
    public static bool IsValid(PermissionArea area, PermissionLevel level) =>
        level == PermissionLevel.None || Get(area).Contains(level);
}
