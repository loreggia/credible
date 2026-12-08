using System.Security.Claims;
using Credible.Server.Authentication;
using Credible.Server.Features.Connection;
using Credible.Shared;
using Credible.Shared.Models.Authentication;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Tests.Features.Connection;

public class GetIdentityTest
{
    [Test]
    public async Task User_IsReturnedWithNameAndEmail()
    {
        var uid = Guid.NewGuid().ToString("D");
        var handler = CreateHandler(
            new Claim(SharedGlobals.ClaimTypes.Uid, uid),
            new Claim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.User.ToString("D")),
            new Claim(Claims.Name, "jane"),
            new Claim(Claims.Email, "jane@example.com")
        );

        var identity = await handler.HandleAsync();

        await Assert.That(identity.Type).IsEqualTo(IdentityType.User);
        await Assert.That(identity.Id).IsEqualTo(uid);
        await Assert.That(identity.Name).IsEqualTo("jane");
        await Assert.That(identity.Email).IsEqualTo("jane@example.com");
    }

    [Test]
    public async Task Client_IsReturnedWithoutEmail()
    {
        var handler = CreateHandler(
            new Claim(SharedGlobals.ClaimTypes.Uid, "pipeline"),
            new Claim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.Client.ToString("D")),
            new Claim(Claims.Name, "Build pipeline")
        );

        var identity = await handler.HandleAsync();

        await Assert.That(identity.Type).IsEqualTo(IdentityType.Client);
        await Assert.That(identity.Id).IsEqualTo("pipeline");
        await Assert.That(identity.Name).IsEqualTo("Build pipeline");
        await Assert.That(identity.Email).IsNull();
    }

    [Test]
    public async Task WithoutIdentityClaims_IsUnauthorized()
    {
        var handler = CreateHandler();

        await Assert.ThrowsAsync<ApiException>(() => handler.HandleAsync());
    }

    private static GetIdentity.Handler CreateHandler(params Claim[] claims) =>
        new(new Accessor(new ClaimsPrincipal(new ClaimsIdentity(claims))));

    private sealed class Accessor(ClaimsPrincipal principal) : IClaimsPrincipalAccessor
    {
        public ClaimsPrincipal ClaimsPrincipal { get; } = principal;
    }
}
