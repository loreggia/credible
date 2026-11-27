using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UserDetail
{
    public sealed class Handler : IRequestHandler<UserDetailRequest, UserDetailResponse>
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

        public async Task<UserDetailResponse> HandleAsync(
            UserDetailRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Users,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var user = await _dbContext
                .Users.Select(u => new
                {
                    u.Uid,
                    u.Email,
                    Groups = u.Groups.Select(g => g.Uid),
                    IsAdmin = u.Roles.Any(r => r.Name == SharedGlobals.Roles.Admin),
                    Roles = u.Roles.Where(r => r.Name != SharedGlobals.Roles.Admin).Select(r => r.Uid),
                })
                .FirstOrDefaultAsync(u => u.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            return new UserDetailResponse(
                user.Uid,
                user.Email!,
                user.IsAdmin,
                user.Groups.ToList(),
                user.Roles.ToList()
            );
        }
    }

    public sealed class RequestValidator : AbstractValidator<UserDetailRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
