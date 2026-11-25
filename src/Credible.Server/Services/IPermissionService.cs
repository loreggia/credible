using Credible.Shared.Models.Permissions;

namespace Credible.Server.Services;

public interface IPermissionService
{
    bool IsAdmin { get; }

    Task<PermissionLevel> GetFolderPermissionAsync(Guid folderUid, CancellationToken cancellationToken = default);

    Task RefreshCacheAsync();

    Task RequireFolderPermissionAsync(
        Guid folderUid,
        PermissionLevel level,
        CancellationToken cancellationToken = default
    );
}
