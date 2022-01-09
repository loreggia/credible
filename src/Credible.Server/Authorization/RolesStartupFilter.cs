using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Authorization;

public class RolesStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            using var scope = app.ApplicationServices.CreateScope();

            ConfigureRolesAsync(scope.ServiceProvider).GetAwaiter().GetResult();

            next(app);
        };
    }

    private static async Task ConfigureRolesAsync(IServiceProvider serviceProvider)
    {
        using var roleManager = serviceProvider.GetRequiredService<RoleManager<Role>>();

        var adminRole = await roleManager.FindByNameAsync(ServerGlobals.Roles.Admin);

        if (adminRole == null)
        {
            adminRole = new Role
            {
                Name = ServerGlobals.Roles.Admin
            };
            await roleManager.CreateAsync(adminRole);
        }

        using var userManager = serviceProvider.GetRequiredService<UserManager<User>>();
        var userCount = await userManager.Users.CountAsync();

        if (userCount == 1)
        {
            var user = await userManager.Users.SingleAsync();
            await userManager.AddToRoleAsync(user, ServerGlobals.Roles.Admin);
        }
    }
}
