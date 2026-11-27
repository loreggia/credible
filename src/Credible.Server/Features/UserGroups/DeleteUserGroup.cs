using Credible.Server.DataAccess;
using Credible.Server.Features.Roles;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.UserGroups;
using FluentValidation;

namespace Credible.Server.Features.UserGroups;

public static class DeleteUserGroup
{
    public sealed class Handler : ICommandHandler<DeleteUserGroupRequest>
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

        public async Task HandleAsync(DeleteUserGroupRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.UserGroups,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext.UserGroups.FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await RoleAssignment.EnsureCanChangeMembershipAsync(
                _permissionService,
                _dbContext,
                [secret.Uid],
                cancellationToken
            );

            _dbContext.UserGroups.Remove(secret);
            await _dbContext.SaveChangesAsync(CancellationToken.None);
            await _permissionService.RefreshCacheAsync();
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteUserGroupRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
