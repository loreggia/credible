using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OpenIddict.Abstractions;

namespace Credible.Server.Services;

public class FolderService : IFolderService
{
    private const string CachePrefix = "Folder_";
    private static readonly SemaphoreSlim _cacheLock = new(1, 1);
    private readonly IMemoryCache _cache;
    private readonly IOpenIddictApplicationManager _clientApplicationManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<FolderService> _logger;

    public FolderService(
        ApplicationDbContext dbContext,
        IOpenIddictApplicationManager clientApplicationManager,
        IMemoryCache cache,
        ILogger<FolderService> logger
    )
    {
        _dbContext = dbContext;
        _clientApplicationManager = clientApplicationManager;
        _cache = cache;
        _logger = logger;
    }

    public async Task<Folder?> GetFolderTreeAsync(
        Guid parentUid = default,
        CancellationToken cancellationToken = default
    )
    {
        _logger.LogDebug("Get folder tree");

        var key = GetCacheKey(parentUid);

        if (_cache.TryGetValue(key, out Folder? folder))
        {
            return folder;
        }

        await _cacheLock.WaitAsync(cancellationToken);

        try
        {
            if (_cache.TryGetValue(key, out folder))
            {
                return folder;
            }

            await LoadCacheAsync();

            return _cache.TryGetValue(key, out folder) ? folder : null;
        }
        finally
        {
            _cacheLock.Release();
        }
    }

    public async Task RefreshCacheAsync()
    {
        _logger.LogInformation("Refreshing folder cache");
        await _cacheLock.WaitAsync();
        try
        {
            await LoadCacheAsync();
        }
        finally
        {
            _cacheLock.Release();
        }
        _logger.LogInformation("Refreshed folder cache");
    }

    private static string GetCacheKey(Guid folderUid)
    {
        return CachePrefix + folderUid.ToString("N");
    }

    private async Task<string> GetPermissionNameAsync(PermissionEntity permission)
    {
        return permission.Type switch
        {
            PermissionType.User => (await _dbContext.Users.FindByUidAsync(permission.ObjectUid))?.Email,
            PermissionType.UserGroup => (await _dbContext.UserGroups.FindByUidAsync(permission.ObjectUid))?.Name,
            PermissionType.Client => await GetClientName(),
            _ => null,
        } ?? permission.ObjectUid.ToString("D");

        async Task<string?> GetClientName()
        {
            var client = await _clientApplicationManager.FindByClientIdAsync(permission.ObjectUid.ToString("D"));
            return client != null ? await _clientApplicationManager.GetDisplayNameAsync(client) : null;
        }
    }

    private async Task<Guid[]> GetPermissionUserUidsAsync(PermissionEntity permission)
    {
        if (permission.Type is PermissionType.Client or PermissionType.User)
        {
            return [permission.ObjectUid];
        }

        if (permission.Type == PermissionType.UserGroup)
        {
            var query = _dbContext
                .UserGroups.Where(g => g.Uid == permission.ObjectUid)
                .SelectMany(g => g.Users.Select(u => u.Uid));
            return await query.ToArrayAsync();
        }

        return [];
    }

    private async Task LoadCacheAsync()
    {
        _logger.LogInformation("Loading folder cache");

        var query = _dbContext
            .Folders.Include(f => f.Permissions)
                .ThenInclude(p => p.Environments)
                    .ThenInclude(e => e.Environment)
            .OrderBy(f => f.SortOrder)
            .AsNoTracking();
        var data = await query.ToListAsync();

        var folders = new Dictionary<long, Folder>();
        var nameCache = new Dictionary<Guid, string>();
        foreach (var folderEntity in data)
        {
            if (!folders.TryGetValue(folderEntity.Id, out var folder))
            {
                folder = new Folder(
                    folderEntity.Id,
                    folderEntity.Uid,
                    folderEntity.Name,
                    folderEntity.ParentId,
                    folderEntity.SortOrder
                );
                folders.Add(folderEntity.Id, folder);
            }

            foreach (var permissionEntity in folderEntity.Permissions)
            {
                var name = await nameCache.GetOrAddAsync(permissionEntity.ObjectUid, async () =>
                    await GetPermissionNameAsync(permissionEntity)
                );

                var userUids = await GetPermissionUserUidsAsync(permissionEntity);

                var permission = new FolderPermission(
                    permissionEntity.Uid,
                    permissionEntity.Level,
                    permissionEntity.Type,
                    permissionEntity.ObjectUid,
                    name,
                    userUids
                )
                {
                    EnvironmentUids = permissionEntity.Environments.Select(e => e.Environment.Uid).ToHashSet(),
                };

                folder.AddPermission(permission);
            }
        }

        var rootFolder = new Folder(0, Guid.Empty, "<Root>", null, 0);
        _cache.Set(GetCacheKey(rootFolder.Uid), rootFolder);

        // link hierarchy
        foreach (var folder in folders.Values)
        {
            var parent = folder.ParentId != null ? folders[folder.ParentId.Value] : rootFolder;

            folder.SetParent(parent);

            _cache.Set(GetCacheKey(folder.Uid), folder);
        }

        _logger.LogInformation("Loaded folder cache");
    }
}
