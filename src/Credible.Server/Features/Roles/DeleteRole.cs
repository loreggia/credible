using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Roles;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Roles;

public static class DeleteRole
{
    public sealed class Handler : ICommandHandler<DeleteRoleRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, RequestValidator validator)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task HandleAsync(DeleteRoleRequest request, CancellationToken cancellationToken = default)
        {
            UpdateRole.RequireAdmin(_permissionService);

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var role = await _dbContext.Roles.FirstOrDefaultAsync(r => r.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            if (role.Name == SharedGlobals.Roles.Admin)
            {
                throw ApiException.BadRequest(RolesTexts.AdminRoleDelete);
            }

            _dbContext.Roles.Remove(role);
            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteRoleRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
