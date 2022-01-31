using System.Security.Claims;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Authentication;

public static class UserManagerExtensions
{
    public static async Task<TUser?> GetUserFromUidAsync<TUser>(this UserManager<TUser> userManager, ClaimsPrincipal principal)
        where TUser : class, IEntity
    {
        var uid = principal.GetUid();
        return await userManager.Users.FirstOrDefaultAsync(u => u.Uid == uid);
    }
}
