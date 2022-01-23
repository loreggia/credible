using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UserGroupDetail
{
    public sealed class Handler : IRequestHandler<UserGroupDetailRequest, UserGroupDetailResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<UserGroupDetailResponse> Handle(UserGroupDetailRequest request, CancellationToken cancellationToken)
        {
            var group = await _dbContext
                .UserGroups
                .Select(g => new
                {
                    g.Uid,
                    Users = g.Users.Select(u => u.Uid)
                })
                .FirstOrDefaultAsync(g => g.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            return new UserGroupDetailResponse(group.Uid, group.Users);
        }
    }
}
