using System.Security.Claims;
using Credible.Server.Authentication;
using Credible.Shared;

namespace Credible.Server.Tests;

internal sealed class TestClaimsPrincipalAccessor : IClaimsPrincipalAccessor
{
    public TestClaimsPrincipalAccessor()
    {
        var claims = new[]
        {
            new Claim(Globals.ClaimTypes.Uid, Guid.Empty.ToString("D")),
            new Claim(Globals.ClaimTypes.Id, "1"),
            new Claim(ClaimTypes.Role, Globals.Roles.Admin)
        };
        ClaimsPrincipal = new ClaimsPrincipal(new ClaimsIdentity(claims));
    }

    public ClaimsPrincipal ClaimsPrincipal { get; }
}
