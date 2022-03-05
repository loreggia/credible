using System.Security.Claims;
using System.Text.Encodings.Web;
using Credible.Server.Services;
using Credible.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace Credible.Server.Authentication;

public class OneTimeTokenAuthenticationHandler : AuthenticationHandler<OneTimeTokenAuthenticationOptions>
{
    public const string DefaultScheme = "OTT";
    private readonly IOneTimeTokenService _tokenService;

    public OneTimeTokenAuthenticationHandler(
        IOptionsMonitor<OneTimeTokenAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ISystemClock clock,
        IOneTimeTokenService tokenService)
        : base(options, logger, encoder, clock)
    {
        _tokenService = tokenService;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Query.TryGetValue(Options.ParameterName, out var token))
        {
            return AuthenticateResult.Fail($"Expected token value in the {Options.ParameterName} query parameter was not found.");
        }

        if (!Guid.TryParse(token, out var guid))
        {
            return AuthenticateResult.Fail("Invalid token format.");
        }

        var tokenModel = await _tokenService.ValidateTokenAsync(guid);

        if (tokenModel == null)
        {
            return AuthenticateResult.Fail("Invalid token.");
        }

        var identity = new ClaimsIdentity(nameof(OneTimeTokenAuthenticationHandler));
        identity.AddClaim(ClaimTypes.NameIdentifier, tokenModel.UserUid.ToString("D"));
        identity.AddClaim(SharedGlobals.ClaimTypes.Uid, tokenModel.UserUid.ToString("D"));
        identity.AddClaims(tokenModel.Scopes.Select(scope => new Claim(OpenIddictConstants.Claims.Private.Scope, scope)));
        var principal = new ClaimsPrincipal(identity);

        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }
}
