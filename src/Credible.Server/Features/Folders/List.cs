using Credible.Server.DataAccess;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class List
{
    public class Handler : IRequestHandler<ListRequest<ListItem>, ListResponse<ListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<ListItem>> Handle(ListRequest<ListItem> request, CancellationToken cancellationToken)
        {
            var query = _dbContext.Folders;

            var totalItems = await query.LongCountAsync(cancellationToken);

            var items = await query
                .OrderBy(f => f.Name)
                .FromListRequest(request, filter => f => EF.Functions.Like(f.Name, $"%{filter}%"))
                .Select(f => new ListItem(f.Uid, f.Name, f.Parent!.Uid, f.Icon))
                .ToArrayAsync(cancellationToken);

            return new ListResponse<ListItem>(totalItems, items);
        }
    }
}
