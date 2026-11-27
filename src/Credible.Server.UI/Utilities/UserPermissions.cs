using Credible.Shared.Models.Account;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// What the signed-in user may do in the UI. The server checks every request again; this only decides what is shown.
/// </summary>
public sealed class UserPermissions
{
    private readonly IReadOnlyDictionary<PermissionArea, PermissionLevel> _areas;

    public UserPermissions(bool isAdmin, IReadOnlyDictionary<PermissionArea, PermissionLevel> areas)
    {
        IsAdmin = isAdmin;
        _areas = areas;
    }

    /// <summary>
    /// No permissions, e.g. while signed out or when they couldn't be loaded.
    /// </summary>
    public static UserPermissions None { get; } = new(false, new Dictionary<PermissionArea, PermissionLevel>());

    public bool IsAdmin { get; }

    public static UserPermissions From(AccountPermissionsResponse response) =>
        new(response.IsAdmin, response.Areas.ToDictionary(a => a.Area, a => a.Level));

    /// <summary>
    /// Whether the user has at least <paramref name="level"/> on <paramref name="area"/>.
    /// </summary>
    /// <param name="area">The area.</param>
    /// <param name="level">The level that's needed.</param>
    public bool Can(PermissionArea area, PermissionLevel level) =>
        IsAdmin || (_areas.TryGetValue(area, out var granted) && granted >= level);

    public bool CanRead(PermissionArea area) => Can(area, PermissionLevel.Read);

    public bool CanWrite(PermissionArea area) => Can(area, PermissionLevel.Write);
}
