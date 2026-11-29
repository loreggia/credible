using Credible.Shared.Models.Permissions;

namespace Credible.Server.Services;

public interface IPermissionService
{
    bool IsAdmin { get; }

    /// <summary>
    /// Whether the current principal is a client application (e.g. the CLI) rather than a user. Clients have no area
    /// permissions; what they may read is controlled by folder permissions.
    /// </summary>
    bool IsClient { get; }

    /// <summary>
    /// Checks that the current user may assign or remove the given roles. Admins may assign any role, other users only
    /// roles that grant no more than they have themselves in every area.
    /// </summary>
    /// <param name="roleUids">The roles that are added or removed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task EnsureCanAssignRolesAsync(IEnumerable<Guid> roleUids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the level the current principal has on an area: Write for admins, the highest level granted by the user's
    /// own roles and the roles of their groups for other users, and None for clients. Read from the database on every
    /// call, so changed roles apply at once.
    /// </summary>
    /// <param name="area">The area.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<PermissionLevel> GetAreaPermissionAsync(PermissionArea area, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the level the current principal has on every area (see <see cref="GetAreaPermissionAsync"/>).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyDictionary<PermissionArea, PermissionLevel>> GetAreaPermissionsAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Gets what the current principal may do in a folder, for the folder itself and for each environment's values.
    /// </summary>
    /// <param name="folderUid">The folder.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<FolderAccess> GetFolderAccessAsync(Guid folderUid, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the level the current principal has on a folder itself: its items, settings and default values. A
    /// permission that's limited to environments counts with at most Read here (see <see cref="FolderAccess"/>).
    /// </summary>
    /// <param name="folderUid">The folder.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<PermissionLevel> GetFolderPermissionAsync(Guid folderUid, CancellationToken cancellationToken = default);

    Task RefreshCacheAsync();

    /// <summary>
    /// Throws a forbidden <see cref="Infrastructure.ApiException"/> unless the current principal has at least
    /// <paramref name="level"/> on <paramref name="area"/>.
    /// </summary>
    /// <param name="area">The area.</param>
    /// <param name="level">The level that's needed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task RequireAreaPermissionAsync(
        PermissionArea area,
        PermissionLevel level,
        CancellationToken cancellationToken = default
    );

    Task RequireFolderPermissionAsync(
        Guid folderUid,
        PermissionLevel level,
        CancellationToken cancellationToken = default
    );
}
