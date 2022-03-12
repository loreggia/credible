using Credible.Server.DataAccess;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class TransformList
{
    public sealed class Handler : IRequestHandler<TransformListRequest, ListResponse<TransformListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<TransformListItem>> Handle(TransformListRequest request, CancellationToken cancellationToken)
        {
            var query = _dbContext
                .Transforms
                .Filtered(request, filter => t => EF.Functions.Like(t.Name, $"%{filter}%"));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var items = await query
                .OrderBy(t => t.Name)
                .Paged(request)
                .Select(t => new TransformListItem(t.Uid, t.Name))
                .ToListAsync(cancellationToken);

            return new ListResponse<TransformListItem>(totalCount, items);
        }
    }
}
