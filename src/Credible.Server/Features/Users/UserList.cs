using Credible.Server.DataAccess;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UserList
{
    public sealed class Handler : IRequestHandler<ListRequest<UserListItem>, ListResponse<UserListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<UserListItem>> Handle(ListRequest<UserListItem> request, CancellationToken cancellationToken)
        {
            var query = _dbContext.Users
                .Filtered(request, filter => g => EF.Functions.Like(g.Email, $"%{filter}%"));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .OrderBy(u => u.Email)
                .Paged(request)
                .Select(u => new UserListItem(u.Uid, u.Email))
                .ToListAsync(cancellationToken);

            return new ListResponse<UserListItem>(totalCount, paged);
        }
    }
}
