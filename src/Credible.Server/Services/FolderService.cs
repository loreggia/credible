using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Credible.Server.Services;

public class FolderService : IFolderService
{
    private static readonly SemaphoreSlim _cacheLock = new(1, 1);
    private static readonly Dictionary<Guid, Folder> _folderCache = new();
    private readonly IOpenIddictApplicationManager _clientApplicationManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<FolderService> _logger;

    public FolderService(ApplicationDbContext dbContext, IOpenIddictApplicationManager clientApplicationManager, ILogger<FolderService> logger)
    {
        _dbContext = dbContext;
        _clientApplicationManager = clientApplicationManager;
        _logger = logger;
    }

    public async Task<Folder?> GetFolderTreeAsync(Guid parentUid = default, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Get folder tree");

        if (_folderCache.TryGetValue(parentUid, out var folder))
        {
            return folder;
        }

        await _cacheLock.WaitAsync(cancellationToken);

        try
        {
            if (_folderCache.TryGetValue(parentUid, out folder))
            {
                return folder;
            }

            await LoadCacheAsync();

            return _folderCache.TryGetValue(parentUid, out folder) ? folder : null;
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

    private async Task<string> GetPermissionNameAsync(PermissionEntity permission)
    {
        return permission.Type switch
        {
            PermissionType.User => (await _dbContext.Users.FindByUidAsync(permission.ObjectUid))?.Email,
            PermissionType.UserGroup => (await _dbContext.UserGroups.FindByUidAsync(permission.ObjectUid))?.Name,
            PermissionType.Client => await GetClientName(),
            _ => null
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
            return new[] { permission.ObjectUid };
        }

        if (permission.Type == PermissionType.UserGroup)
        {
            var query = _dbContext
                .UserGroups
                .Where(g => g.Uid == permission.ObjectUid)
                .SelectMany(g => g.Users.Select(u => u.Uid));
            return await query.ToArrayAsync();
        }

        return Array.Empty<Guid>();
    }

    private async Task LoadCacheAsync()
    {
        _logger.LogInformation("Loading folder cache");

        var query = _dbContext
            .Folders
            .Include(f => f.Permissions)
            .AsNoTracking();
        var data = await query.ToListAsync();

        var folders = new Dictionary<long, Folder>();
        var nameCache = new Dictionary<Guid, string>();
        foreach (var folderEntity in data)
        {
            if (!folders.TryGetValue(folderEntity.Id, out var folder))
            {
                folder = new Folder(folderEntity.Id, folderEntity.Uid, folderEntity.Name, folderEntity.ParentId);
                folders.Add(folderEntity.Id, folder);
            }

            foreach (var permissionEntity in folderEntity.Permissions)
            {
                var name = await nameCache.GetOrAddAsync(
                    permissionEntity.ObjectUid,
                    async () => await GetPermissionNameAsync(permissionEntity));

                var userUids = await GetPermissionUserUidsAsync(permissionEntity);

                var permission = new FolderPermission(
                    permissionEntity.Uid,
                    permissionEntity.Level,
                    permissionEntity.Type,
                    permissionEntity.ObjectUid,
                    name,
                    userUids);

                folder.AddPermission(permission);
            }
        }

        _folderCache.Clear();
        var rootFolder = new Folder(0, Guid.Empty, "<Root>", null);
        _folderCache.Add(rootFolder.Uid, rootFolder);

        // link hierarchy
        foreach (var folder in folders.Values)
        {
            var parent = folder.ParentId != null
                ? folders[folder.ParentId.Value]
                : rootFolder;

            folder.SetParent(parent);

            _folderCache.Add(folder.Uid, folder);
        }

        _logger.LogInformation("Loaded folder cache");
    }
}
