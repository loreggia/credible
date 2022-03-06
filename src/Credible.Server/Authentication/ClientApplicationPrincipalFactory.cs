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
        var application = await _applicationManager.FindByClientIdAsync(clientId) ??
                          throw new InvalidOperationException("The application cannot be found.");
        var displayName = await _applicationManager.GetDisplayNameAsync(application) ?? clientId;

        // Create a new ClaimsIdentity containing the claims that
        // will be used to create an id_token, a token or a code.
        var identity = new ClaimsIdentity(
            TokenValidationParameters.DefaultAuthenticationType,
            Claims.Name, Claims.Role);

        // add claims
        identity.AddClaim(Claims.Subject, clientId, Destinations.AccessToken, Destinations.IdentityToken);
        identity.AddClaim(Claims.Name, displayName, Destinations.AccessToken, Destinations.IdentityToken);
        identity.AddClaim(SharedGlobals.ClaimTypes.Uid, clientId, Destinations.AccessToken, Destinations.IdentityToken);
        identity.AddClaim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.Client.ToString("D"), Destinations.AccessToken, Destinations.IdentityToken);

        foreach (var scope in scopes)
        {
            identity.AddClaim(Claims.Private.Scope, scope);
        }

        return new ClaimsPrincipal(identity);
    }
}
