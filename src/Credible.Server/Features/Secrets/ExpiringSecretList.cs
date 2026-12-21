using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Lists the secret values that have expired or expire within <see cref="SecretsOptions.ExpiryWarningDays"/>, in the
/// folders the caller may read, soonest first. Revoked values aren't listed.
/// </summary>
public static class ExpiringSecretList
{
    public sealed class Handler : IRequestHandler<ListResponse<ExpiringSecretListItem>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly SecretExpiries _expiries;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService,
            SecretExpiries expiries
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
            _expiries = expiries;
        }

        public async Task<ListResponse<ExpiringSecretListItem>> HandleAsync(
            CancellationToken cancellationToken = default
        )
        {
            // few values expire, so they're compared in memory (SQLite can't compare its stored offsets)
            var values = await _dbContext
                .SecretValues.Where(v => v.ExpiresAt != null && v.RevokedAt == null)
                .Select(v => new
                {
                    ExpiresAt = v.ExpiresAt!.Value,
                    SecretUid = v.Secret.Uid,
                    v.Secret.Name,
                    v.Secret.Kind,
                    FolderUid = v.Secret.Folder.Uid,
                    EnvironmentUid = v.Environment == null ? (Guid?)null : v.Environment.Uid,
                    Environment = v.Environment == null ? null : v.Environment.Name,
                })
                .ToListAsync(cancellationToken);

            var limit = _expiries.WarningLimit;
            var folders = new Dictionary<Guid, (Folder? Folder, FolderAccess Access)>();
            var items = new List<ExpiringSecretListItem>();
            foreach (var value in values.Where(v => v.ExpiresAt <= limit).OrderBy(v => v.ExpiresAt))
            {
                if (!folders.TryGetValue(value.FolderUid, out var entry))
                {
                    var access = await _permissionService.GetFolderAccessAsync(value.FolderUid, cancellationToken);
                    var tree =
                        access.Level >= PermissionLevel.Read
                            ? await _folderService.GetFolderTreeAsync(value.FolderUid, cancellationToken)
                            : null;
                    entry = (tree, access);
                    folders[value.FolderUid] = entry;
                }

                // an override is only listed if the environment's values can be read
                var folder = entry.Folder;
                if (folder != null && entry.Access.CanRead(value.EnvironmentUid))
                {
                    items.Add(
                        new ExpiringSecretListItem(
                            value.SecretUid,
                            value.FolderUid,
                            folder.GetItemPath(value.Name),
                            value.Environment,
                            _expiries.Of(value.ExpiresAt)!,
                            value.Kind
                        )
                    );
                }
            }

            return new ListResponse<ExpiringSecretListItem>(items.Count, items);
        }
    }
}
