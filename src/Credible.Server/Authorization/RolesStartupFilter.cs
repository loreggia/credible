using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Microsoft.AspNetCore.Identity;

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
        using var roleManager = serviceProvider.GetRequiredService<RoleManager<RoleEntity>>();

        var adminRole = await roleManager.FindByNameAsync(SharedGlobals.Roles.Admin);

        if (adminRole == null)
        {
            adminRole = new RoleEntity
            {
                Name = SharedGlobals.Roles.Admin
            };
            await roleManager.CreateAsync(adminRole);
        }
    }
}
