using Credible.Server.DataAccess;
using Credible.Server.Features.Clients;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models.Home;
using Credible.Shared.Models.Permissions;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Home;

/// <summary>
/// Counts what the home page shows, as far as the caller may see it.
/// </summary>
public static class HomeSummaryQuery
{
    public sealed class Handler : IRequestHandler<HomeSummary>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
        }

        public async Task<HomeSummary> HandleAsync(CancellationToken cancellationToken = default)
        {
            var root = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken)
                ?? throw ApiException.NotFound();

            // the folder tree is cached, so checking each folder doesn't query the database
            var folderIds = new List<long>();
            foreach (var folder in root.SelfAndDescendants().Where(f => f.Uid != Guid.Empty))
            {
                if (
                    await _permissionService.GetFolderPermissionAsync(folder.Uid, cancellationToken)
                    >= PermissionLevel.Read
                )
                {
                    folderIds.Add(folder.Id);
                }
            }

            var secrets = await _dbContext
                .Secrets.Where(s => folderIds.Contains(s.FolderId))
                .LongCountAsync(cancellationToken);
            var transforms = await _dbContext
                .Transforms.Where(t => folderIds.Contains(t.FolderId))
                .LongCountAsync(cancellationToken);
            var environments = await _dbContext.Environments.LongCountAsync(cancellationToken);

            var areas = await _permissionService.GetAreaPermissionsAsync(cancellationToken);
            bool CanRead(PermissionArea area) => areas[area] >= PermissionLevel.Read;

            long? clients = CanRead(PermissionArea.Clients)
                ? await _dbContext
                    .Set<OpenIddictEntityFrameworkCoreApplication>()
                    .Where(ClientKeys.IsManaged)
                    .LongCountAsync(cancellationToken)
                : null;
            long? users = CanRead(PermissionArea.Users)
                ? await _dbContext.Users.LongCountAsync(cancellationToken)
                : null;
            long? userGroups = CanRead(PermissionArea.UserGroups)
                ? await _dbContext.UserGroups.LongCountAsync(cancellationToken)
                : null;

            return new HomeSummary(secrets, folderIds.Count, transforms, environments, clients, users, userGroups);
        }
    }
}
