using System.Security.Claims;
using Credible.Server.Infrastructure;
using Credible.Shared;

namespace Credible.Server.Authorization;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUid(this ClaimsPrincipal principal)
    {
        var uid = principal.FindFirst(SharedGlobals.ClaimTypes.Uid)?.Value;
        if (uid != null)
        {
            return Guid.Parse(uid);
        }

        throw ApiException.Unauthorized();
    }
}
