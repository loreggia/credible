using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Users;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Users;

public static class ResetUserPassword
{
    public sealed class Handler : IRequestHandler<ResetUserPasswordRequest, ResetUserPasswordResponse>
    {
        private readonly UserManager<UserEntity> _userManager;

        public Handler(UserManager<UserEntity> userManager)
        {
            _userManager = userManager;
        }

        public async Task<ResetUserPasswordResponse> Handle(ResetUserPasswordRequest request, CancellationToken cancellationToken)
        {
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

    public sealed class Validator : AbstractValidator<ResetUserPasswordRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
