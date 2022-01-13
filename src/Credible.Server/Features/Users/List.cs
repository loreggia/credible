using Credible.Server.DataAccess;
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
            var query = _dbContext.Users;

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .OrderBy(u => u.Email)
                .FromListRequest(request, filter => g => g.UserName.Contains(filter) || g.Email.Contains(filter))
                .Select(u => new ListItem(u.Uid, u.Email))
                .ToListAsync(cancellationToken);

            return new ListResponse<ListItem>(totalCount, paged);
        }
    }
}
