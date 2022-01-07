using System.Security.Claims;

namespace Credible.Server.Authentication;

public class HttpContextClaimsPrincipalAccessor : IClaimsPrincipalAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextClaimsPrincipalAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public ClaimsPrincipal ClaimsPrincipal => _httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal();
}
