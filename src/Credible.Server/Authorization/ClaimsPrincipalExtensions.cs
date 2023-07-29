using System.Security.Claims;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models.Authentication;

namespace Credible.Server.Authorization;

public static class ClaimsPrincipalExtensions
{
    public static IdentityType? GetIdentityType(this ClaimsPrincipal principal)
    {
        var type = principal.FindFirstValue(SharedGlobals.ClaimTypes.IdentityType);
        if (Enum.TryParse<IdentityType>(type, out var identityType))
        {
            return identityType;
        }

        return null;
    }

    public static Guid? GetUid(this ClaimsPrincipal principal)
    {
        var uid = principal.FindFirstValue(SharedGlobals.ClaimTypes.Uid);
        return uid != null ? Guid.Parse(uid) : null;
    }

    public static Guid RequireUid(this ClaimsPrincipal principal)
    {
        return principal.GetUid() ?? throw ApiException.Unauthorized();
    }
}
