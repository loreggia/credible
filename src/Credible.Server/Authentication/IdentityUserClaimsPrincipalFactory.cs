using System.Security.Claims;
using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Credible.Server.Authentication;

public class IdentityUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<UserEntity, RoleEntity>
{
    public IdentityUserClaimsPrincipalFactory(
        UserManager<UserEntity> userManager,
        RoleManager<RoleEntity> roleManager,
        IOptions<IdentityOptions> options)
        : base(userManager, roleManager, options)
    {
    }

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
            identity.AddClaim(new Claim(SharedGlobals.ClaimTypes.Uid, user.Uid.ToString("D")));
        }

        return principal;
    }
}
