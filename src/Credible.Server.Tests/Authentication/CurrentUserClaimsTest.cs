using System.Security.Claims;
using Credible.Server.Areas.Identity.Controllers;
using Credible.Shared;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Tests.Authentication;

/// <summary>
/// The principal of a refreshed token: the user's claims as they are now, with the token's scopes and authorization.
/// </summary>
public class CurrentUserClaimsTest
{
    [Test]
    public async Task RefreshedToken_HasTheUsersCurrentRoles_AndKeepsItsScopesAndAuthorization()
    {
        var stored = new ClaimsPrincipal(
            new ClaimsIdentity(
                [
                    new Claim(Claims.Subject, "user"),
                    new Claim(Claims.Name, "old name"),
                    new Claim(Claims.Role, SharedGlobals.Roles.Admin),
                ],
                "stored",
                Claims.Name,
                Claims.Role
            )
        );
        stored.SetScopes(SharedGlobals.Scopes.Api, Scopes.OfflineAccess);
        stored.SetResources("resource");
        stored.SetAuthorizationId("authorization");

        // the admin role was taken away since the login
        var current = new ClaimsPrincipal(
            new ClaimsIdentity(
                [new Claim(Claims.Subject, "user"), new Claim(Claims.Name, "new name")],
                "Identity.Application",
                Claims.Name,
                Claims.Role
            )
        );

        var principal = AuthorizationController.WithCurrentUserClaims(stored, current);

        await Assert.That(principal.IsInRole(SharedGlobals.Roles.Admin)).IsFalse();
        await Assert.That(principal.FindAll(Claims.Name).Select(c => c.Value)).IsEquivalentTo(["new name"]);
        await Assert.That(principal.GetClaim(Claims.Subject)).IsEqualTo("user");
        await Assert.That(principal.GetScopes()).IsEquivalentTo([SharedGlobals.Scopes.Api, Scopes.OfflineAccess]);
        await Assert.That(principal.GetResources()).IsEquivalentTo(["resource"]);
        await Assert.That(principal.GetAuthorizationId()).IsEqualTo("authorization");
    }
}
