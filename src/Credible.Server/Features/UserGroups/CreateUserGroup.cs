using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class CreateUserGroup
{
    public sealed class Handler : IRequestHandler<CreateUserGroupRequest, CreateUserGroupResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, RequestValidator validator)
        {
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<CreateUserGroupResponse> HandleAsync(CreateUserGroupRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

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
                    .ToListAsync(CancellationToken.None);

                entity.Users.AddRange(users);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return new CreateUserGroupResponse(entity.Uid, entity.Name);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateUserGroupRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
