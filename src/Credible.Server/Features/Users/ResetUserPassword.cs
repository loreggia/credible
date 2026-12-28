using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Roles;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class ResetUserPassword
{
    public sealed class Handler : IRequestHandler<ResetUserPasswordRequest, ResetUserPasswordResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly IIdentityEmailService _emailService;
        private readonly UserManager<UserEntity> _userManager;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            UserManager<UserEntity> userManager,
            IIdentityEmailService emailService,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _userManager = userManager;
            _emailService = emailService;
            _validator = validator;
        }

        public async Task<ResetUserPasswordResponse> HandleAsync(
            ResetUserPasswordRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Users,
                PermissionLevel.Write,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var user = await _userManager
                .Users.Include(u => u.Roles)
                .FirstOrDefaultAsync(u => u.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            RoleAssignment.EnsureCanEditUser(_permissionService, user);

            // users created by an administrator before the address was confirmed on creation couldn't sign in
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                var updateResult = await _userManager.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    throw ApiException.Error(
                        UsersTexts.PasswordResetFailed,
                        updateResult.Errors.Select(e => e.Description).ToArray()
                    );
                }
            }

            if (!request.GeneratePassword)
            {
                var mailSent = await _emailService.TrySendSetPasswordMessageAsync(user, isNewAccount: false);
                return new ResetUserPasswordResponse(user.Uid, mailSent, null);
            }

            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var password = Guid.NewGuid().ToString();
            var result = await _userManager.ResetPasswordAsync(user, resetToken, password);

            if (!result.Succeeded)
            {
                throw ApiException.Error(
                    UsersTexts.PasswordResetFailed,
                    result.Errors.Select(e => e.Description).ToArray()
                );
            }

            return new ResetUserPasswordResponse(user.Uid, false, password);
        }
    }

    public sealed class RequestValidator : AbstractValidator<ResetUserPasswordRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
