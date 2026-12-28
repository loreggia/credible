using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Roles;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class UpdateUser
{
    public sealed class Handler : ICommandHandler<UpdateUserRequest>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly IIdentityEmailService _emailService;
        private readonly UserManager<UserEntity> _userManager;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            UserManager<UserEntity> userManager,
            IIdentityEmailService emailService,
            ApplicationDbContext dbContext,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _userManager = userManager;
            _emailService = emailService;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task HandleAsync(UpdateUserRequest request, CancellationToken cancellationToken = default)
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Users,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var user = await _userManager
                .Users.Include(u => u.Groups)
                .Include(u => u.Roles)
                .FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            RoleAssignment.EnsureCanEditUser(_permissionService, user);

            var isAdmin = RoleAssignment.IsAdmin(user);
            if (request.IsAdmin != isAdmin)
            {
                if (!_permissionService.IsAdmin)
                {
                    throw ApiException.Forbidden(UsersTexts.ChangeAdministratorsForbidden);
                }

                if (!request.IsAdmin)
                {
                    await RoleAssignment.EnsureNotLastAdminAsync(_dbContext, user, cancellationToken);
                }
            }

            if (request.Groups != null)
            {
                var groupUids = request.Groups.ToHashSet();
                var currentUids = user.Groups.Select(g => g.Uid).ToHashSet();
                await RoleAssignment.EnsureCanChangeMembershipAsync(
                    _permissionService,
                    _dbContext,
                    groupUids.Except(currentUids).Concat(currentUids.Except(groupUids)),
                    cancellationToken
                );

                var groups = await _dbContext
                    .UserGroups.Where(g => groupUids.Contains(g.Uid))
                    .ToListAsync(cancellationToken);

                user.Groups.Clear();
                user.Groups.AddRange(groups);
            }

            if (request.Roles != null)
            {
                await RoleAssignment.SetRolesAsync(
                    _permissionService,
                    _dbContext,
                    user.Roles,
                    request.Roles,
                    cancellationToken
                );
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            if (request.Groups != null)
            {
                await _permissionService.RefreshCacheAsync();
            }

            if (user.Email != request.Email)
            {
                user.Email = request.Email;
                user.UserName = request.Email;
                user.EmailConfirmed = false;

                var result = await _userManager.UpdateAsync(user);

                if (!result.Succeeded)
                {
                    throw ApiException.Error(
                        UsersTexts.UpdateFailed,
                        result.Errors.Select(e => e.Description).ToArray()
                    );
                }

                await _emailService.SendEmailConfirmationAsync(user, isOwnRequest: false);
            }

            if (request.IsAdmin && !isAdmin)
            {
                await _userManager.AddToRoleAsync(user, SharedGlobals.Roles.Admin);
            }
            else if (!request.IsAdmin && isAdmin)
            {
                await _userManager.RemoveFromRoleAsync(user, SharedGlobals.Roles.Admin);
            }
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateUserRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
        }
    }
}
