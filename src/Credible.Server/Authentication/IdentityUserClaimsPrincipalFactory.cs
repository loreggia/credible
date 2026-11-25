using System.Security.Claims;
using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Credible.Shared.Models.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Authentication;

public class IdentityUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<UserEntity, RoleEntity>
{
    public IdentityUserClaimsPrincipalFactory(
        UserManager<UserEntity> userManager,
        RoleManager<RoleEntity> roleManager,
        IOptions<IdentityOptions> options
    )
        : base(userManager, roleManager, options) { }

    public override async Task<ClaimsPrincipal> CreateAsync(UserEntity user)
    {
        var principal = await base.CreateAsync(user);

        if (principal.Identity is ClaimsIdentity identity)
        {
            var existing = identity.FindFirst(SharedGlobals.ClaimTypes.Uid);
            if (existing != null)
            {
                identity.RemoveClaim(existing);
            }
            identity.AddClaim(SharedGlobals.ClaimTypes.Uid, user.Uid.ToString("D"));
            identity.AddClaim(SharedGlobals.ClaimTypes.IdentityType, IdentityType.User.ToString("D"));

            identity.SetDestinations(claim =>
                claim.Type switch
                {
                    SharedGlobals.ClaimTypes.Uid or SharedGlobals.ClaimTypes.IdentityType => new[]
                    {
                        Destinations.AccessToken,
                        Destinations.IdentityToken,
                    },
                    _ => new[] { Destinations.AccessToken },
                }
            );
        }

        return principal;
    }
}
