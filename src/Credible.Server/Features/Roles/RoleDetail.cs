using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Roles;

public static class RoleDetail
{
    public sealed class Handler : IRequestHandler<RoleDetailRequest, RoleDetailResponse>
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

        public async Task<RoleDetailResponse> HandleAsync(
            RoleDetailRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await RoleList.RequireRoleReadAsync(_permissionService, cancellationToken);

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var role = await _dbContext
                .Roles.Where(r => r.Uid == request.Uid)
                .Select(r => new
                {
                    r.Uid,
                    r.Name,
                    r.Description,
                    Permissions = r.Permissions.Select(p => new { p.Area, p.Level }).ToList(),
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw ApiException.NotFound();

            return new RoleDetailResponse(
                role.Uid,
                role.Name!,
                role.Description,
                role.Permissions.OrderBy(p => p.Area).Select(p => new AreaPermission(p.Area, p.Level)).ToList()
            );
        }
    }

    public sealed class RequestValidator : AbstractValidator<RoleDetailRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
