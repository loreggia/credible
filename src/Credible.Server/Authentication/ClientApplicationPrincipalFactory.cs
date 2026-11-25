using System.Security.Claims;
using Credible.Shared;
using Credible.Shared.Models.Authentication;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Authentication;

public class ClientApplicationPrincipalFactory
{
    private readonly IOpenIddictApplicationManager _applicationManager;

    public ClientApplicationPrincipalFactory(IOpenIddictApplicationManager applicationManager)
    {
        _applicationManager = applicationManager;
    }

    public async Task<ClaimsPrincipal> CreatePrincipalAsync(string clientId, IEnumerable<string> scopes)
    {
        var application = await _applicationManager.FindByClientIdAsync(clientId)
            ?? throw new InvalidOperationException("The application cannot be found.");
        var displayName = await _applicationManager.GetDisplayNameAsync(application) ?? clientId;

        // Create a new ClaimsIdentity containing the claims that will be used to create an id_token, a token or a code.
        var identity = new ClaimsIdentity(
            TokenValidationParameters.DefaultAuthenticationType,
            Claims.Name,
            Claims.Role
        );

        // add claims
        identity.AddClaim(Claims.Subject, clientId);
        identity.AddClaim(Claims.Name, displayName);
        identity.AddClaim(SharedGlobals.ClaimTypes.Uid, clientId);
        identity.AddClaim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.Client.ToString("D"));

        foreach (var scope in scopes)
        {
            identity.AddClaim(Claims.Private.Scope, scope);
        }

        identity.SetDestinations(claim =>
            claim.Type switch
            {
                Claims.Subject
                or Claims.Name
                or SharedGlobals.ClaimTypes.Uid
                or SharedGlobals.ClaimTypes.IdentityType => new[]
                {
                    Destinations.AccessToken,
                    Destinations.IdentityToken,
                },
                _ => new[] { Destinations.AccessToken },
            }
        );

        return new ClaimsPrincipal(identity);
    }
}
