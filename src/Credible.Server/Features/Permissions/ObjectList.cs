using Credible.Server.DataAccess;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Permissions;

public static class ObjectList
{
    public sealed class Handler : IRequestHandler<ListRequest<ObjectListItem>, ListResponse<ObjectListItem>>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<ListResponse<ObjectListItem>> Handle(ListRequest<ObjectListItem> request, CancellationToken cancellationToken)
        {
            var users = _dbContext.Users.Select(u => new { Type = PermissionType.User, Uid = u.Uid, Name = u.Email });
            var userGroups = _dbContext.UserGroups.Select(g => new { Type = PermissionType.UserGroup, Uid = g.Uid, Name = g.Name });
            var query = users.Union(userGroups)
                .Filtered(request, f => x => EF.Functions.Like(x.Name, $"%{f}%"));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var result = await query
                .OrderBy(x => x.Uid)
                .Paged(request)
                .Select(x => new ObjectListItem(x.Type, x.Uid, x.Name))
                .ToListAsync(cancellationToken);

            return new ListResponse<ObjectListItem>(totalCount, result);
        }
    }
}
