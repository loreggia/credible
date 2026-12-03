using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Roles;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class CreateUser
{
    public sealed class Handler : IRequestHandler<CreateUserRequest, CreateUserResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly IIdentityEmailService _emailService;
        private readonly UserManager<UserEntity> _userManager;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            UserManager<UserEntity> userManager,
            ApplicationDbContext dbContext,
            IIdentityEmailService emailService,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _userManager = userManager;
            _emailService = emailService;
            _dbContext = dbContext;
            _validator = validator;
        }

        public async Task<CreateUserResponse> HandleAsync(
            CreateUserRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Users,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            if (request.IsAdmin && !_permissionService.IsAdmin)
            {
                throw ApiException.Forbidden("Only administrators can create administrators.");
            }

            if (request.Groups != null)
            {
                await RoleAssignment.EnsureCanChangeMembershipAsync(
                    _permissionService,
                    _dbContext,
                    request.Groups,
                    cancellationToken
                );
            }

            if (request.Roles != null)
            {
                await _permissionService.EnsureCanAssignRolesAsync(request.Roles, cancellationToken);
            }

            // an administrator vouches for the address: without a confirmed address the user can't sign in or reset
            // their password. The user sets their password with the link in the mail sent below.
            var user = new UserEntity
            {
                UserName = request.Email,
                Email = request.Email,
                EmailConfirmed = true,
            };

            var result = await _userManager.CreateAsync(user);

            if (!result.Succeeded)
            {
                throw ApiException.Error(
                    "Failed to create the user.",
                    result.Errors.Select(e => e.Description).ToArray()
                );
            }

            if (request.Groups != null)
            {
                var groups = await _dbContext
                    .UserGroups.Where(g => request.Groups.Contains(g.Uid))
                    .ToListAsync(CancellationToken.None);

                user.Groups.AddRange(groups);
            }

            if (request.Roles != null)
            {
                await RoleAssignment.SetRolesAsync(
                    _permissionService,
                    _dbContext,
                    user.Roles,
                    request.Roles,
                    CancellationToken.None
                );
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            var isAdmin = request.IsAdmin;
            if (isAdmin)
            {
                var addToRoleResult = await _userManager.AddToRoleAsync(user, SharedGlobals.Roles.Admin);
                isAdmin = addToRoleResult.Succeeded;
            }

            var mailSent = await _emailService.TrySendSetPasswordMessageAsync(user, isNewAccount: true);

            return new CreateUserResponse(user.Uid, user.Email, isAdmin, mailSent);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateUserRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Email).NotEmpty().EmailAddress();
        }
    }
}
