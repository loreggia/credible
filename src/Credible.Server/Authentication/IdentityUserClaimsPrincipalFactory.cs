using System.Security.Claims;
using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Credible.Server.Authentication;

public class IdentityUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<User, Role>
{
    public IdentityUserClaimsPrincipalFactory(
        UserManager<User> userManager,
        RoleManager<Role> roleManager,
        IOptions<IdentityOptions> options)
        : base(userManager, roleManager, options)
    {
    }

    public override async Task<ClaimsPrincipal> CreateAsync(User user)
    {
        var principal = await base.CreateAsync(user);

        if (principal.Identity is ClaimsIdentity identity)
        {
            identity.AddClaim(new Claim(Globals.ClaimTypes.Uid, user.Uid.ToString("D")));
        }

        return principal;
    }
}
