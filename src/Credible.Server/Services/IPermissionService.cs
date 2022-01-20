using Credible.Shared.Models.Permissions;

namespace Credible.Server.Services;

public interface IPermissionService
{
    Task<PermissionLevel> GetFolderPermissionAsync(Guid folderUid, CancellationToken cancellationToken = default);
}
