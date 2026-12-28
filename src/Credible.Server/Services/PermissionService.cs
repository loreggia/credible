using System.Globalization;
using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.Extensions;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Shared;
using Credible.Shared.Models.Authentication;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Services;

public class PermissionService : IPermissionService
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
    private readonly ApplicationDbContext _dbContext;
    private readonly IFolderService _folderService;

    public PermissionService(
        IFolderService folderService,
        IClaimsPrincipalAccessor claimsPrincipalAccessor,
        ApplicationDbContext dbContext
    )
    {
        _folderService = folderService;
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
        _dbContext = dbContext;
    }

    public bool IsAdmin => _claimsPrincipalAccessor.ClaimsPrincipal.IsInRole(SharedGlobals.Roles.Admin);

    public bool IsClient => _claimsPrincipalAccessor.ClaimsPrincipal.GetIdentityType() == IdentityType.Client;

    public async Task EnsureCanAssignRolesAsync(
        IEnumerable<Guid> roleUids,
        CancellationToken cancellationToken = default
    )
    {
        var uids = roleUids.Distinct().ToList();
        if (uids.Count == 0)
        {
            return;
        }

        var roles = await _dbContext
            .Roles.Where(r => uids.Contains(r.Uid))
            .Select(r => new { r.Name, Permissions = r.Permissions.Select(p => new { p.Area, p.Level }).ToList() })
            .ToListAsync(cancellationToken);

        if (roles.Count != uids.Count)
        {
            throw ApiException.BadRequest(RolesTexts.Unknown);
        }

        if (IsAdmin)
        {
            return;
        }

        var own = await GetAreaPermissionsAsync(cancellationToken);
        foreach (var role in roles)
        {
            if (role.Name == SharedGlobals.Roles.Admin || role.Permissions.Any(p => p.Level > own[p.Area]))
            {
                throw ApiException.Forbidden(
                    string.Format(CultureInfo.CurrentCulture, RolesTexts.AssignTooMuch, role.Name)
                );
            }
        }
    }

    public async Task<PermissionLevel> GetAreaPermissionAsync(
        PermissionArea area,
        CancellationToken cancellationToken = default
    )
    {
        var permissions = await GetAreaPermissionsAsync(cancellationToken);
        return permissions[area];
    }

    public async Task<IReadOnlyDictionary<PermissionArea, PermissionLevel>> GetAreaPermissionsAsync(
        CancellationToken cancellationToken = default
    )
    {
        return await LoadAreaPermissionsAsync(cancellationToken);
    }

    public async Task<FolderAccess> GetFolderAccessAsync(Guid folderUid, CancellationToken cancellationToken = default)
    {
        if (IsAdmin)
        {
            return new FolderAccess(null, null, isAdmin: true, IsClient);
        }

        var userUid = _claimsPrincipalAccessor.ClaimsPrincipal.GetUid();
        var folder = userUid == null ? null : await _folderService.GetFolderTreeAsync(folderUid, cancellationToken);
        return new FolderAccess(folder, userUid, isAdmin: false, IsClient);
    }

    public async Task<PermissionLevel> GetFolderPermissionAsync(
        Guid folderUid,
        CancellationToken cancellationToken = default
    )
    {
        var access = await GetFolderAccessAsync(folderUid, cancellationToken);
        return access.Level;
    }

    public async Task RefreshCacheAsync()
    {
        await _folderService.RefreshCacheAsync();
    }

    public async Task RequireAreaPermissionAsync(
        PermissionArea area,
        PermissionLevel level,
        CancellationToken cancellationToken = default
    )
    {
        var permission = await GetAreaPermissionAsync(area, cancellationToken);

        if (permission < level)
        {
            throw ApiException.Forbidden(
                string.Format(
                    CultureInfo.CurrentCulture,
                    PermissionsTexts.NeedsArea,
                    level.GetDisplayName(),
                    area.GetDisplayName()
                )
            );
        }
    }

    public async Task RequireFolderPermissionAsync(
        Guid folderUid,
        PermissionLevel level,
        CancellationToken cancellationToken = default
    )
    {
        var permission = await GetFolderPermissionAsync(folderUid, cancellationToken);

        if (permission < level)
        {
            throw ApiException.Forbidden(
                string.Format(CultureInfo.CurrentCulture, PermissionsTexts.NeedsFolder, level.GetDisplayName())
            );
        }
    }

    private async Task<IReadOnlyDictionary<PermissionArea, PermissionLevel>> LoadAreaPermissionsAsync(
        CancellationToken cancellationToken
    )
    {
        var result = Enum.GetValues<PermissionArea>().ToDictionary(a => a, _ => PermissionLevel.None);

        if (IsAdmin)
        {
            foreach (var area in result.Keys)
            {
                result[area] = PermissionLevel.Write;
            }

            return result;
        }

        var principal = _claimsPrincipalAccessor.ClaimsPrincipal;
        var userUid = principal.GetUid();
        if (userUid == null || principal.GetIdentityType() != IdentityType.User)
        {
            return result;
        }

        var granted = await _dbContext
            .RolePermissions.Where(p =>
                p.Role.Users.Any(u => u.Uid == userUid.Value)
                || p.Role.UserGroups.Any(g => g.Users.Any(u => u.Uid == userUid.Value))
            )
            .Select(p => new { p.Area, p.Level })
            .ToListAsync(cancellationToken);

        foreach (var permission in granted)
        {
            if (result.TryGetValue(permission.Area, out var current) && permission.Level > current)
            {
                result[permission.Area] = permission.Level;
            }
        }

        return result;
    }
}
