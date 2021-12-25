using Credible.Server.DataAccess;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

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
            var query = _dbContext.Secrets;

            var totalCount = await query.CountAsync(cancellationToken);

            var pagedQuery = query.Paged(request.Offset, request.Count);

            var result = await pagedQuery
                .Select(s => new ListItem(s.Uid, s.Name))
                .ToArrayAsync(cancellationToken);

            return new ListResponse<ListItem>(totalCount, result);
        }
    }
}
