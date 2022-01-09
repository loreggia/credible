using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class List
{
    public sealed class Handler : IRequestHandler<ListRequest<ListItem>, ListResponse<ListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<ListItem>> Handle(ListRequest<ListItem> request, CancellationToken cancellationToken)
        {
            IQueryable<UserGroup> query = _dbContext.UserGroups;

            var totalCount = await query.LongCountAsync(cancellationToken);

            if (request.Filter != null)
            {
                query = query.Where(g => g.Name.Contains(request.Filter));
            }

            var paged = await query
                .Paged(request.PageIndex, request.PageSize)
                .Select(g => new ListItem(g.Uid, g.Name))
                .ToListAsync(cancellationToken);

            return new ListResponse<ListItem>(totalCount, paged);
        }
    }
}
