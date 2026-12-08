using System.Security.Claims;
using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models.Authentication;
using Credible.Shared.Models.Connection;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Features.Connection;

/// <summary>
/// Who the request is authenticated as, from the access token's claims.
/// </summary>
public static class GetIdentity
{
    public sealed class Handler : IRequestHandler<ConnectionIdentityResponse>
    {
        private readonly IClaimsPrincipalAccessor _principalAccessor;

        public Handler(IClaimsPrincipalAccessor principalAccessor)
        {
            _principalAccessor = principalAccessor;
        }

        public Task<ConnectionIdentityResponse> HandleAsync(CancellationToken cancellationToken = default)
        {
            var principal = _principalAccessor.ClaimsPrincipal;
            var type = principal.GetIdentityType() ?? throw ApiException.Unauthorized();
            var id = principal.FindFirstValue(SharedGlobals.ClaimTypes.Uid) ?? throw ApiException.Unauthorized();
            var name = principal.FindFirstValue(Claims.Name) ?? id;
            var email = type == IdentityType.User ? principal.FindFirstValue(Claims.Email) : null;

            return Task.FromResult(new ConnectionIdentityResponse(type, id, name, email));
        }
    }
}
