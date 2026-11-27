using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Roles;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class CreateUserGroup
{
    public sealed class Handler : IRequestHandler<CreateUserGroupRequest, CreateUserGroupResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly RequestValidator _validator;

        public Handler(IPermissionService permissionService, ApplicationDbContext dbContext, RequestValidator validator)
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<CreateUserGroupResponse> HandleAsync(
            CreateUserGroupRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.UserGroups,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = new UserGroupEntity { Name = request.Name };

            await _dbContext.UserGroups.AddAsync(entity, cancellationToken);

            if (request.Users != null)
            {
                var users = await _dbContext
                    .Users.Where(u => request.Users.Contains(u.Uid))
                    .ToListAsync(CancellationToken.None);

                entity.Users.AddRange(users);
            }

            if (request.Roles != null)
            {
                await RoleAssignment.SetRolesAsync(
                    _permissionService,
                    _dbContext,
                    entity.Roles,
                    request.Roles,
                    cancellationToken
                );
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);
            await _permissionService.RefreshCacheAsync();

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
