using System.Security.Claims;
using Credible.Server.Authentication;
using Credible.Shared;
using Credible.Shared.Models.Authentication;

namespace Credible.Server.Tests;

internal sealed class TestClaimsPrincipalAccessor : IClaimsPrincipalAccessor
{
    private readonly Guid _defaultUserUid;

    public TestClaimsPrincipalAccessor()
    {
        _defaultUserUid = Guid.NewGuid();
        UseNormalUser();
    }

    public ClaimsPrincipal ClaimsPrincipal { get; private set; } = null!;
    public Guid UserUid { get; private set; }

    public void UseAdminUser(Guid? userUid = null)
    {
        userUid ??= _defaultUserUid;

        var adminClaims = new[]
        {
            new Claim(SharedGlobals.ClaimTypes.Uid, userUid.Value.ToString("D")),
            new Claim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.User.ToString("D")),
            new Claim(ClaimTypes.Role, SharedGlobals.Roles.Admin),
        };
        var adminPrincipal = new ClaimsPrincipal(new ClaimsIdentity(adminClaims));
        ClaimsPrincipal = adminPrincipal;
        UserUid = userUid.Value;
    }

    /// <summary>
    /// Uses a client application, e.g. the CLI with client credentials.
    /// </summary>
    /// <param name="clientId">The client's id, a GUID as the server creates them.</param>
    public void UseClient(Guid? clientId = null)
    {
        clientId ??= Guid.NewGuid();

        var clientClaims = new[]
        {
            new Claim(SharedGlobals.ClaimTypes.Uid, clientId.Value.ToString("D")),
            new Claim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.Client.ToString("D")),
        };

        ClaimsPrincipal = new ClaimsPrincipal(new ClaimsIdentity(clientClaims));
        UserUid = clientId.Value;
    }

    public void UseNormalUser(Guid? userUid = null)
    {
        userUid ??= _defaultUserUid;

        var normalClaims = new[]
        {
            new Claim(SharedGlobals.ClaimTypes.Uid, userUid.Value.ToString("D")),
            new Claim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.User.ToString("D")),
        };
        var normalPrincipal = new ClaimsPrincipal(new ClaimsIdentity(normalClaims));

        ClaimsPrincipal = normalPrincipal;
        UserUid = userUid.Value;
    }
}
