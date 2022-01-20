using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class List
{
    public sealed class Handler : IRequestHandler<ListRequest<UserGroupListItem>, ListResponse<UserGroupListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<UserGroupListItem>> Handle(ListRequest<UserGroupListItem> request, CancellationToken cancellationToken)
        {
            IQueryable<UserGroupEntity> query = _dbContext
                .UserGroups
                .OrderBy(g => g.Name);

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .FromListRequest(request, filter => g => EF.Functions.Like(g.Name, $"%{filter}%"))
                .Select(g => new UserGroupListItem(g.Uid, g.Name))
                .ToListAsync(cancellationToken);

            return new ListResponse<UserGroupListItem>(totalCount, paged);
        }
    }
}
