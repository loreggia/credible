using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UserList
{
    public sealed class Handler : IRequestHandler<UserListRequest, ListResponse<UserListItem>>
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

        public async Task<ListResponse<UserListItem>> HandleAsync(
            UserListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Users,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var query = _dbContext.Users.Filtered(request, filter => g => g.Email!.ToLower().Contains(filter));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .OrderBy(u => u.Email)
                .Paged(request)
                .Select(u => new UserListItem(u.Uid, u.Email!, u.Roles.Any(r => r.Name == SharedGlobals.Roles.Admin)))
                .ToListAsync(cancellationToken);

            return new ListResponse<UserListItem>(totalCount, paged);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UserListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
