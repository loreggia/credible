using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class ResetUserPassword
{
    public sealed class Handler : IRequestHandler<ResetUserPasswordRequest, ResetUserPasswordResponse>
    {
        private readonly UserManager<UserEntity> _userManager;
        private readonly RequestValidator _validator;

        public Handler(UserManager<UserEntity> userManager, RequestValidator validator)
        {
            _userManager = userManager;
            _validator = validator;
        }

        public async Task<ResetUserPasswordResponse> HandleAsync(
            ResetUserPasswordRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var password = Guid.NewGuid().ToString();
            var result = await _userManager.ResetPasswordAsync(user, resetToken, password);

            if (!result.Succeeded)
            {
                throw ApiException.Error("Password reset failed.", result.Errors.Select(e => e.Description).ToArray());
            }

            return new ResetUserPasswordResponse(user.Uid, password);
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
