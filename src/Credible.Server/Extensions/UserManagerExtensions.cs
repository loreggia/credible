using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Extensions;

public static class UserManagerExtensions
{
    public static string GetUserUid(this UserManager<UserEntity> userManager, UserEntity user)
    {
        return user.Uid.ToString("D");
    }
}
