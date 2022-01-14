using Credible.Server.DataAccess;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class List
{
    public class Handler : IRequestHandler<ListRequest<FolderListItem>, ListResponse<FolderListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<FolderListItem>> Handle(ListRequest<FolderListItem> request, CancellationToken cancellationToken)
        {
            var query = _dbContext.Folders;

            var totalItems = await query.LongCountAsync(cancellationToken);

            var items = await query
                .OrderBy(f => f.Name)
                .FromListRequest(request, filter => f => EF.Functions.Like(f.Name, $"%{filter}%"))
                .Select(f => new FolderListItem(f.Uid, f.Name, f.Parent!.Uid, f.Icon))
                .ToArrayAsync(cancellationToken);

            return new ListResponse<FolderListItem>(totalItems, items);
        }
    }
}
