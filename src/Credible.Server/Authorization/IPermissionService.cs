using Credible.Shared.Models.Permissions;

namespace Credible.Server.Authorization;

public interface IPermissionService
{
    void ClearCache();

    Task<PermissionLevel> GetFolderPermissionAsync(Guid folderUid, CancellationToken cancellationToken = default);
}
