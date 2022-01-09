using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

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
            IQueryable<User> query = _dbContext.Users;

            var totalCount = await query.LongCountAsync(cancellationToken);

            if (request.Filter != null)
            {
                query = query.Where(g => g.UserName.Contains(request.Filter) || g.Email.Contains(request.Filter));
            }

            var paged = await query
                .Paged(request.PageIndex, request.PageSize)
                .Select(u => new ListItem(u.Uid, u.UserName, u.Email))
                .ToListAsync(cancellationToken);

            return new ListResponse<ListItem>(totalCount, paged);
        }
    }
}
