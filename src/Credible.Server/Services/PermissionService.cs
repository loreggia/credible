using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Services;

public class PermissionService : IPermissionService
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
    private readonly IFolderService _folderService;

    public PermissionService(IFolderService folderService, IClaimsPrincipalAccessor claimsPrincipalAccessor)
    {
        _folderService = folderService;
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
    }

    public bool IsAdmin => _claimsPrincipalAccessor.ClaimsPrincipal.IsInRole(SharedGlobals.Roles.Admin);

    public async Task<PermissionLevel> GetFolderPermissionAsync(
        Guid folderUid,
        CancellationToken cancellationToken = default
    )
    {
        if (IsAdmin)
        {
            return PermissionLevel.Write;
        }

        var userUid = _claimsPrincipalAccessor.ClaimsPrincipal.GetUid();
        if (userUid == null)
        {
            return PermissionLevel.Deny;
        }

        var folder = await _folderService.GetFolderTreeAsync(folderUid, cancellationToken);
        if (folder == null)
        {
            return PermissionLevel.Deny;
        }

        return folder.GetPermission(userUid.Value);
    }

    public async Task RefreshCacheAsync()
    {
        await _folderService.RefreshCacheAsync();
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
            throw ApiException.Forbidden($"This needs {level} permission on the folder.");
        }
    }
}
