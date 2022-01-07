using System.Security.Claims;

namespace Credible.Server.Authentication;

public interface IClaimsPrincipalAccessor
{
    ClaimsPrincipal ClaimsPrincipal { get; }
}
