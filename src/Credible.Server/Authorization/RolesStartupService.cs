using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Authorization;

public class RolesStartupService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;

    public RolesStartupService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<RoleEntity>>();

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

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
