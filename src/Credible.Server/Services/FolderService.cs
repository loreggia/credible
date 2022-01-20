using Credible.Server.DataAccess;
using Credible.Server.Models;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Services;

public class FolderService : IFolderService
{
    private static readonly SemaphoreSlim CacheLock = new(1, 1);
    private static readonly Dictionary<Guid, Folder> FolderCache = new();
    private readonly ApplicationDbContext _dbContext;

    public FolderService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Folder?> GetFolderTreeAsync(Guid? parentUid = null, CancellationToken cancellationToken = default)
    {
        parentUid ??= Guid.Empty;

        if (FolderCache.TryGetValue(parentUid.Value, out var folder))
        {
            return folder;
        }

        await CacheLock.WaitAsync(cancellationToken);

        if (cancellationToken.IsCancellationRequested)
        {
            CacheLock.Release();
            return null;
        }

        if (FolderCache.TryGetValue(parentUid.Value, out folder))
        {
            return folder;
        }

        try
        {
            await LoadCacheAsync();
        }
        finally
        {
            CacheLock.Release();
        }

        return FolderCache.TryGetValue(parentUid.Value, out folder) ? folder : null;
    }

    public async Task RefreshCacheAsync()
    {
        await CacheLock.WaitAsync();
        try
        {
            await LoadCacheAsync();
        }
        finally
        {
            CacheLock.Release();
        }
    }

    private async Task LoadCacheAsync()
    {
        var query = from folder in _dbContext.Folders
                    from permission in folder.Permissions.DefaultIfEmpty()
                    from userGroupUser in permission.UserGroup!.Users.DefaultIfEmpty()
                    select new
                    {
                        folder.Id,
                        folder.Uid,
                        folder.ParentId,
                        folder.Name,
                        Permission = new
                        {
                            Uid = (Guid?)permission.Uid,
                            Level = (PermissionLevel?)permission.Level,
                            UserUid = (Guid?)permission.User!.Uid,
                            UserName = (string?)permission.User.Email,
                            UserGroupUid = (Guid?)permission.UserGroup!.Uid,
                            UserGroupUserUid = (Guid?)userGroupUser.Uid,
                            UserGroupName = (string?)permission.UserGroup.Name
                        }
                    };
        var data = await query.AsNoTracking().ToListAsync();

        var folders = new Dictionary<long, Folder>();
        foreach (var item in data)
        {
            if (!folders.TryGetValue(item.Id, out var folder))
            {
                folder = new Folder(item.Id, item.Uid, item.Name, item.ParentId);
                folders.Add(item.Id, folder);
            }

            var objectUid = item.Permission.UserUid ?? item.Permission.UserGroupUid;
            var userUid = item.Permission.UserUid ?? item.Permission.UserGroupUserUid;
            if (objectUid == null || item.Permission.Uid == null || item.Permission.Level == null)
            {
                continue;
            }

            var permissionType = item.Permission.UserUid != null
                ? PermissionType.User
                : PermissionType.UserGroup;
            var permission = new FolderPermission(
                item.Permission.Uid.Value,
                item.Permission.Level.Value,
                permissionType,
                objectUid.Value,
                item.Permission.UserName ?? item.Permission.UserGroupName!);

            if (userUid != null)
            {
                permission.AddUser(userUid.Value);
            }

            folder.AddPermission(permission);
        }

        FolderCache.Clear();
        var rootFolder = new Folder(0, Guid.Empty, "<Root>", null);
        FolderCache.Add(rootFolder.Uid, rootFolder);

        // link hierarchy
        foreach (var folder in folders.Values)
        {
            var parent = folder.ParentId != null
                ? folders[folder.ParentId.Value]
                : rootFolder;

            folder.SetParent(parent);

            FolderCache.Add(folder.Uid, folder);
        }
    }
}
