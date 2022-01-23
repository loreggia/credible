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
            var query = _dbContext.Folders
                .Filtered(request, filter => f => EF.Functions.Like(f.Name, $"%{filter}%"));

            var totalItems = await query.LongCountAsync(cancellationToken);

            var items = await query
                .OrderBy(f => f.Name)
                .Paged(request)
                .Select(f => new FolderListItem(f.Uid, f.Name, f.Parent!.Uid, f.Icon))
                .ToArrayAsync(cancellationToken);

            var permitted = await items.WhereAsync(
                async item => await _permissionService.GetFolderPermissionAsync(item.Uid, cancellationToken) != PermissionLevel.Deny,
                cancellationToken);

            return new ListResponse<FolderListItem>(totalItems, permitted);
        }
    }
}
