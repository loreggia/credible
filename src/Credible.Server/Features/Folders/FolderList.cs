using Credible.Server.DataAccess;
using Credible.Server.Services;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class FolderList
{
    public class Handler : IRequestHandler<ListRequest<FolderListItem>, ListResponse<FolderListItem>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<ListResponse<FolderListItem>> Handle(ListRequest<FolderListItem> request, CancellationToken cancellationToken)
        {
            var data = await _dbContext
                .Folders
                .Filtered(request, filter => f => EF.Functions.Like(f.Name, $"%{filter}%"))
                .Select(f => new { f.Uid, f.Name, f.Icon, ParentUid = (Guid?)f.Parent!.Uid })
                .OrderBy(f => f.Name)
                .ToListAsync();

            var permitted = (await data
                .WhereAsync(
                    async item => await _permissionService.GetFolderPermissionAsync(item.Uid, cancellationToken) != PermissionLevel.Deny,
                    cancellationToken)
                )
                .ToList();

            var totalItems = permitted.Count;

            var items = permitted
                .Paged(request)
                .Select(x => new FolderListItem(x.Uid, x.Name, x.ParentUid, x.Icon))
                .ToArray();

            return new ListResponse<FolderListItem>(totalItems, items);
        }
    }
}
