using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Roles;

/// <summary>
/// Assigns roles to users and groups, and keeps non-admins from granting more than they have themselves.
/// </summary>
public static class RoleAssignment
{
    /// <summary>
    /// Throws unless the current user may change group memberships of <paramref name="groupUids"/>: the roles of these
    /// groups must not grant more than the current user has.
    /// </summary>
    /// <param name="permissionService">The permission service.</param>
    /// <param name="dbContext">The database context.</param>
    /// <param name="groupUids">The groups whose members change.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task EnsureCanChangeMembershipAsync(
        IPermissionService permissionService,
        ApplicationDbContext dbContext,
        IEnumerable<Guid> groupUids,
        CancellationToken cancellationToken
    )
    {
        if (permissionService.IsAdmin)
        {
            return;
        }

        var uids = groupUids.ToList();
        var roleUids = await dbContext
            .UserGroups.Where(g => uids.Contains(g.Uid))
            .SelectMany(g => g.Roles.Select(r => r.Uid))
            .Distinct()
            .ToListAsync(cancellationToken);

        await permissionService.EnsureCanAssignRolesAsync(roleUids, cancellationToken);
    }

    /// <summary>
    /// Throws unless the current user may edit <paramref name="user"/>: only admins may edit admins.
    /// </summary>
    /// <param name="permissionService">The permission service.</param>
    /// <param name="user">The user that's edited, with its roles loaded.</param>
    public static void EnsureCanEditUser(IPermissionService permissionService, UserEntity user)
    {
        if (!permissionService.IsAdmin && IsAdmin(user))
        {
            throw ApiException.Forbidden(RolesTexts.ChangeAdministratorsForbidden);
        }
    }

    /// <summary>
    /// Throws if <paramref name="user"/> is the last administrator.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="user">The user that loses the administrator role, with its roles loaded.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task EnsureNotLastAdminAsync(
        ApplicationDbContext dbContext,
        UserEntity user,
        CancellationToken cancellationToken
    )
    {
        if (!IsAdmin(user))
        {
            return;
        }

        var otherAdmins = await dbContext.Users.CountAsync(
            u => u.Id != user.Id && u.Roles.Any(r => r.Name == SharedGlobals.Roles.Admin),
            cancellationToken
        );
        if (otherAdmins == 0)
        {
            throw ApiException.BadRequest(RolesTexts.AdministratorRequired);
        }
    }

    public static bool IsAdmin(UserEntity user) => user.Roles.Any(r => r.Name == SharedGlobals.Roles.Admin);

    /// <summary>
    /// Sets the custom roles (all but the administrator role) of <paramref name="roles"/> to
    /// <paramref name="roleUids"/>, after checking that the current user may add and remove them.
    /// </summary>
    /// <param name="permissionService">The permission service.</param>
    /// <param name="dbContext">The database context.</param>
    /// <param name="roles">The roles of a user or group, loaded from the database.</param>
    /// <param name="roleUids">The custom roles to have.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public static async Task SetRolesAsync(
        IPermissionService permissionService,
        ApplicationDbContext dbContext,
        List<RoleEntity> roles,
        IEnumerable<Guid> roleUids,
        CancellationToken cancellationToken
    )
    {
        var wanted = roleUids.ToHashSet();
        var requested = await dbContext.Roles.Where(r => wanted.Contains(r.Uid)).ToListAsync(cancellationToken);

        if (requested.Count != wanted.Count || requested.Any(r => r.Name == SharedGlobals.Roles.Admin))
        {
            throw ApiException.BadRequest(RolesTexts.Unknown);
        }

        var current = roles.Where(r => r.Name != SharedGlobals.Roles.Admin).ToList();
        var removed = current.Where(r => !wanted.Contains(r.Uid)).ToList();
        var added = requested.Where(r => current.All(c => c.Uid != r.Uid)).ToList();

        await permissionService.EnsureCanAssignRolesAsync(added.Concat(removed).Select(r => r.Uid), cancellationToken);

        foreach (var role in removed)
        {
            roles.Remove(role);
        }

        roles.AddRange(added);
    }
}
