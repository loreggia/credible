using Credible.Server.DataAccess;
using Credible.Server.Features.Roles;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class DeleteUser
{
    public sealed class Handler : ICommandHandler<DeleteUserRequest>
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

        public async Task HandleAsync(DeleteUserRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Users,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var entity = await _dbContext
                .Users.Include(u => u.Roles)
                .FirstOrDefaultAsync(u => u.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            RoleAssignment.EnsureCanEditUser(_permissionService, entity);
            await RoleAssignment.EnsureNotLastAdminAsync(_dbContext, entity, cancellationToken);

            _dbContext.Users.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteUserRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
