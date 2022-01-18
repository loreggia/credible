using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Authorization;

public class PermissionService : IPermissionService
{
    private static readonly Dictionary<Guid, Dictionary<Guid, PermissionLevel>> FolderCache = new();
    private static readonly SemaphoreSlim Lock = new(1, 1);

    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
    private readonly ApplicationDbContext _dbContext;

    public PermissionService(ApplicationDbContext dbContext, IClaimsPrincipalAccessor claimsPrincipalAccessor)
    {
        _dbContext = dbContext;
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
    }

    public void ClearCache()
    {
        Lock.Wait();
        FolderCache.Clear();
        Lock.Release();
    }

    public async Task<PermissionLevel> GetFolderPermissionAsync(Guid folderUid, CancellationToken cancellationToken = default)
    {
        if (_claimsPrincipalAccessor.ClaimsPrincipal.IsInRole(Globals.Roles.Admin))
        {
            return PermissionLevel.Write;
        }

        var userUid = _claimsPrincipalAccessor.ClaimsPrincipal.GetUserUid();

        if (FolderCache.TryGetValue(folderUid, out var targetCache) && targetCache.TryGetValue(userUid, out var level))
        {
            return level;
        }

        await Lock.WaitAsync(cancellationToken);
        try
        {
            if (FolderCache.TryGetValue(folderUid, out targetCache) && targetCache.TryGetValue(userUid, out level))
            {
                return level;
            }

            await LoadFolderCacheAsync(cancellationToken);
        }
        finally
        {
            Lock.Release();
        }

        return FolderCache.TryGetValue(folderUid, out targetCache) && targetCache.TryGetValue(userUid, out level) ? level : PermissionLevel.Deny;
    }

    private static Dictionary<Guid, PermissionLevel> GetOrCreateFolderCache(Guid folderUid)
    {
        if (!FolderCache.TryGetValue(folderUid, out var result))
        {
            result = new Dictionary<Guid, PermissionLevel>();
            FolderCache.Add(folderUid, result);
        }
        return result;
    }

    private static Folder? GetParent(IDictionary<Guid, Folder> folders, Guid? uid)
    {
        if (uid == null)
        {
            return null;
        }

        return folders.TryGetValue(uid.Value, out var parent) ? parent : null;
    }

    private static void MergePermission(IDictionary<Guid, PermissionLevel> target, Guid userUid, PermissionLevel level)
    {
        if (target.TryGetValue(userUid, out var existingLevel))
        {
            target[userUid] = (PermissionLevel)Math.Max((int)existingLevel, (int)level);
        }
        else
        {
            target.Add(userUid, level);
        }
    }

    private async Task LoadFolderCacheAsync(CancellationToken cancellationToken)
    {
        var query = from folder in _dbContext.Folders
                    from permission in folder.Permissions.DefaultIfEmpty()
                    from userGroupUser in permission.UserGroup!.Users.DefaultIfEmpty()
                    select new
                    {
                        FolderUid = folder.Uid,
                        ParentFolderUid = (Guid?)folder.Parent!.Uid,
                        Level = (PermissionLevel?)permission.Level,
                        UserUid = (Guid?)permission.User!.Uid,
                        UserGroupUserUid = (Guid?)userGroupUser.Uid
                    };
        var data = await query.ToListAsync(cancellationToken);

        // create folder hierarchy to correctly handle inheritance
        var folders = new Dictionary<Guid, Folder>();
        foreach (var item in data)
        {
            var userUid = item.UserUid ?? item.UserGroupUserUid;
            if (item.Level == null || userUid == null)
            {
                continue;
            }

            if (!folders.TryGetValue(item.FolderUid, out var folder))
            {
                folder = new Folder
                {
                    Uid = item.FolderUid,
                    ParentUid = item.ParentFolderUid
                };
                folders.Add(item.FolderUid, folder);
            }

            MergePermission(folder.Permissions, userUid.Value, item.Level.Value);
        }

        // fill cache
        foreach (var folder in folders.Values)
        {
            var folderCache = GetOrCreateFolderCache(folder.Uid);

            foreach (var folderPermission in folder.Permissions)
            {
                MergePermission(folderCache, folderPermission.Key, folderPermission.Value);
            }

            var parent = GetParent(folders, folder.ParentUid);
            while (parent != null)
            {
                foreach (var parentPermission in parent.Permissions)
                {
                    MergePermission(folderCache, parentPermission.Key, parentPermission.Value);
                }

                parent = GetParent(folders, parent.ParentUid);
            }
        }
    }

    private class Folder
    {
        public Guid? ParentUid { get; set; }
        public Dictionary<Guid, PermissionLevel> Permissions { get; } = new();
        public Guid Uid { get; set; }
    }
}
