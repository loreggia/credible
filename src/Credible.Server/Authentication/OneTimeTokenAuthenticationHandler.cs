using System.Security.Claims;
using System.Text.Encodings.Web;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Services;
using Credible.Shared.Models.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Authentication;

public class OneTimeTokenAuthenticationHandler : AuthenticationHandler<OneTimeTokenAuthenticationOptions>
{
    public const string DefaultScheme = "OTT";
    private readonly ClientApplicationPrincipalFactory _clientApplicationPrincipalFactory;
    private readonly SignInManager<UserEntity> _signInManager;
    private readonly IOneTimeTokenService _tokenService;

    public OneTimeTokenAuthenticationHandler(
        IOptionsMonitor<OneTimeTokenAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IOneTimeTokenService tokenService,
        SignInManager<UserEntity> signInManager,
        ClientApplicationPrincipalFactory clientApplicationPrincipalFactory
    )
        : base(options, logger, encoder)
    {
        _tokenService = tokenService;
        _signInManager = signInManager;
        _clientApplicationPrincipalFactory = clientApplicationPrincipalFactory;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Query.TryGetValue(Options.ParameterName, out var token))
        {
            return AuthenticateResult.Fail(
                $"Expected token value in the {Options.ParameterName} query parameter was not found."
            );
        }

        if (!Guid.TryParse(token, out var guid))
        {
            return AuthenticateResult.Fail("Invalid token format.");
        }

        var tokenModel = await _tokenService.ValidateAndDeleteTokenAsync(guid);

        if (tokenModel == null)
        {
            return AuthenticateResult.Fail("Invalid token.");
        }

        ClaimsPrincipal principal;

        switch (tokenModel.IdentityType)
        {
            case IdentityType.User:
                var user = await _signInManager.UserManager.Users.FirstOrDefaultAsync(u =>
                    u.Uid == tokenModel.IdentityUid
                );

                if (user == null || user.LockoutEnd > DateTimeOffset.Now)
                {
                    return AuthenticateResult.Fail("Invalid user.");
                }

                principal = await _signInManager.CreateUserPrincipalAsync(user);
                principal.SetClaims(Claims.Private.Scope, tokenModel.Scopes);
                break;

            case IdentityType.Client:
                principal = await _clientApplicationPrincipalFactory.CreatePrincipalAsync(
                    tokenModel.IdentityUid.ToString(),
                    tokenModel.Scopes
                );
                break;

            default:
                return AuthenticateResult.Fail("Invalid token.");
        }

        // we need to recreate the identity to specify the correct authentication type
        var identity = new ClaimsIdentity(
            principal.Claims,
            nameof(OneTimeTokenAuthenticationHandler),
            Claims.Name,
            Claims.Role
        );
        principal = new ClaimsPrincipal(identity);

        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
