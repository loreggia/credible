using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.UserGroups;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class CreateUserGroup
{
    public sealed class Handler : IRequestHandler<CreateUserGroupRequest, CreateUserGroupResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<CreateUserGroupResponse> Handle(CreateUserGroupRequest request, CancellationToken cancellationToken)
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

            return new CreateUserGroupResponse(entity.Uid, entity.Name);
        }
    }
}
