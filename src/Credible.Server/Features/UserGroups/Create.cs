using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.UserGroups;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class Create
{
    public sealed class Handler : IRequestHandler<UserGroupCreateRequest, UserGroupCreateResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<UserGroupCreateResponse> Handle(UserGroupCreateRequest request, CancellationToken cancellationToken)
        {
            var entity = new UserGroupEntity
            {
                Name = request.Name
            };

            await _dbContext.UserGroups.AddAsync(entity, cancellationToken);

            if (request.Users != null)
            {
                var users = await _dbContext
                    .Users
                    .Where(u => request.Users.Contains(u.Uid))
                    .ToListAsync(cancellationToken);

                entity.Users.AddRange(users);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new UserGroupCreateResponse(entity.Uid, entity.Name);
        }
    }
}
