using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.UserGroups;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.UserGroups;

public static class UserGroupList
{
    public sealed class Handler : IRequestHandler<UserGroupListRequest, ListResponse<UserGroupListItem>>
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

        public async Task<ListResponse<UserGroupListItem>> HandleAsync(
            UserGroupListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.UserGroups,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var query = _dbContext.UserGroups.Filtered(request, filter => g => g.Name.ToLower().Contains(filter));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .OrderBy(g => g.Name)
                .Paged(request)
                .Select(g => new UserGroupListItem(g.Uid, g.Name))
                .ToListAsync(cancellationToken);

            return new ListResponse<UserGroupListItem>(totalCount, paged);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UserGroupListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
