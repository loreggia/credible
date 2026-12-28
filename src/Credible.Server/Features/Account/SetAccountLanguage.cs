using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Shared;
using Credible.Shared.Models.Account;
using Credible.Shared.Models.Authentication;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Account;

/// <summary>
/// Sets the signed-in user's language, which applies wherever they sign in.
/// </summary>
public static class SetAccountLanguage
{
    public sealed class Handler : ICommandHandler<SetAccountLanguageRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IClaimsPrincipalAccessor _principalAccessor;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IClaimsPrincipalAccessor principalAccessor,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _principalAccessor = principalAccessor;
            _validator = validator;
        }

        public async Task HandleAsync(SetAccountLanguageRequest request, CancellationToken cancellationToken = default)
        {
            var principal = _principalAccessor.ClaimsPrincipal;
            if (principal.GetIdentityType() != IdentityType.User)
            {
                // a client has no account
                throw ApiException.Forbidden();
            }

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var uid = principal.RequireUid();
            var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Uid == uid, cancellationToken)
                ?? throw ApiException.NotFound();

            user.Language = request.Language;

            await _dbContext.SaveChangesAsync(CancellationToken.None);
        }
    }

    public sealed class RequestValidator : AbstractValidator<SetAccountLanguageRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Language)
                .Must(l => l == null || Languages.Supported.Contains(l))
                .WithMessage(_ => AccountTexts.LanguageNotSupported);
        }
    }
}
