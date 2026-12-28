using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Roles;

public static class RoleList
{
    public sealed class Handler : IRequestHandler<RoleListRequest, ListResponse<RoleListItem>>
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

        public async Task<ListResponse<RoleListItem>> HandleAsync(
            RoleListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await RequireRoleReadAsync(_permissionService, cancellationToken);

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var query = _dbContext.Roles.Filtered(request, filter => r => r.Name!.ToLower().Contains(filter));

            var totalCount = await query.LongCountAsync(cancellationToken);

            var paged = await query
                .OrderBy(r => r.Name)
                .Paged(request)
                .Select(r => new RoleListItem(r.Uid, r.Name!, r.Description, r.Name == SharedGlobals.Roles.Admin))
                .ToListAsync(cancellationToken);

            return new ListResponse<RoleListItem>(totalCount, paged);
        }
    }

    public sealed class RequestValidator : AbstractValidator<RoleListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }

    /// <summary>
    /// Roles can be read by those who assign them: users with Read on users or user groups.
    /// </summary>
    /// <param name="permissionService">The permission service.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal static async Task RequireRoleReadAsync(
        IPermissionService permissionService,
        CancellationToken cancellationToken
    )
    {
        var permissions = await permissionService.GetAreaPermissionsAsync(cancellationToken);
        if (
            permissions[PermissionArea.Users] < PermissionLevel.Read
            && permissions[PermissionArea.UserGroups] < PermissionLevel.Read
        )
        {
            throw ApiException.Forbidden(PermissionsTexts.NeedsUsersOrUserGroups);
        }
    }
}
