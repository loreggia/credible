using Credible.Server.Models;

namespace Credible.Server.Services;

public interface IFolderService
{
    Task<Folder?> GetFolderTreeAsync(Guid? parentUid, CancellationToken cancellationToken = default);

    Task RefreshCacheAsync();
}
