using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UserGroupDetail
{
    public sealed class Handler : IRequestHandler<UserGroupDetailRequest, UserGroupDetailResponse>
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

        public async Task<UserGroupDetailResponse> HandleAsync(
            UserGroupDetailRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.UserGroups,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var group = await _dbContext
                .UserGroups.Select(g => new
                {
                    g.Uid,
                    g.Name,
                    Users = g.Users.Select(u => u.Uid),
                    Roles = g.Roles.Select(r => r.Uid),
                })
                .FirstOrDefaultAsync(g => g.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            return new UserGroupDetailResponse(group.Uid, group.Name, group.Users.ToList(), group.Roles.ToList());
        }
    }

    public sealed class RequestValidator : AbstractValidator<UserGroupDetailRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
