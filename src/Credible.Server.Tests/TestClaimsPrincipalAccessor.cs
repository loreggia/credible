using System.Security.Claims;
using Credible.Server.Authentication;
using Credible.Shared;

namespace Credible.Server.Tests;

internal sealed class TestClaimsPrincipalAccessor : IClaimsPrincipalAccessor
{
    private readonly ClaimsPrincipal _adminPrincipal;
    private readonly ClaimsPrincipal _normalPrincipal;

    public TestClaimsPrincipalAccessor()
    {
        UserUid = Guid.NewGuid();

        var adminClaims = new[]
        {
            new Claim(Globals.ClaimTypes.Uid, UserUid.ToString("D")),
            new Claim(Globals.ClaimTypes.Id, "1"),
            new Claim(ClaimTypes.Role, Globals.Roles.Admin)
        };
        _adminPrincipal = new ClaimsPrincipal(new ClaimsIdentity(adminClaims));

        var normalClaims = new[]
        {
            new Claim(Globals.ClaimTypes.Uid, UserUid.ToString("D")),
            new Claim(Globals.ClaimTypes.Id, "1")
        };
        _normalPrincipal = new ClaimsPrincipal(new ClaimsIdentity(normalClaims));

        ClaimsPrincipal = _normalPrincipal;
    }

    public ClaimsPrincipal ClaimsPrincipal { get; private set; }
    public Guid UserUid { get; }

    public void UseAdminUser()
    {
        ClaimsPrincipal = _adminPrincipal;
    }

    public void UseNormalUser()
    {
        ClaimsPrincipal = _normalPrincipal;
    }
}
