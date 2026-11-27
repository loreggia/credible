using Credible.Server.DataAccess;
using Credible.Server.Features.Roles;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UpdateUserGroup
{
    public sealed class Handler : ICommandHandler<UpdateUserGroupRequest>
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

        public async Task HandleAsync(UpdateUserGroupRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.UserGroups,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext
                .UserGroups.Include(g => g.Users)
                .Include(g => g.Roles)
                .FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            if (request.Users != null || request.Roles != null)
            {
                await RoleAssignment.EnsureCanChangeMembershipAsync(
                    _permissionService,
                    _dbContext,
                    [entity.Uid],
                    cancellationToken
                );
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

            entity.Name = request.Name;

            if (request.Users != null)
            {
                var users = await _dbContext
                    .Users.Where(u => request.Users.Contains(u.Uid))
                    .ToListAsync(CancellationToken.None);
                entity.Users.Clear();
                entity.Users.AddRange(users);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);
            await _permissionService.RefreshCacheAsync();
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateUserGroupRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
