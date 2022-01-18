using System.Security.Claims;
using Credible.Shared;

namespace Credible.Server.Authorization;

public static class ClaimsPrincipalExtensions
{
    public static long GetUserId(this ClaimsPrincipal principal)
    {
        var claimValue = principal.Claims.Single(c => c.Type == Globals.ClaimTypes.Id).Value;
        return long.Parse(claimValue);
    }

    public static Guid GetUserUid(this ClaimsPrincipal principal)
    {
        var claimValue = principal.Claims.Single(c => c.Type == Globals.ClaimTypes.Uid).Value;
        return Guid.Parse(claimValue);
    }
}
