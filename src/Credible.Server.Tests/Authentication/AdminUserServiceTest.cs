using Credible.Server.Authentication;
using Credible.Server.DataAccess.Entities;
using Credible.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Authentication;

public class AdminUserServiceTest : DbContextTest
{
    private AdminUserService Service => ServiceProvider.GetRequiredService<AdminUserService>();
    private UserManager<UserEntity> UserManager => ServiceProvider.GetRequiredService<UserManager<UserEntity>>();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        var roleManager = ServiceProvider.GetRequiredService<RoleManager<RoleEntity>>();
        await roleManager.CreateAsync(new RoleEntity { Name = SharedGlobals.Roles.Admin });
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddTestIdentity();
        services.AddScoped<AdminUserService>();
    }

    [Test]
    public async Task NewUser_IsCreatedAsAdminWithoutPassword()
    {
        var (user, result) = await Service.GetOrCreateAdminAsync("admin@example.com");

        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(user).IsNotNull();

        var saved = await UserManager.FindByNameAsync("admin@example.com");
        await Assert.That(saved).IsNotNull();
        await Assert.That(saved!.Email).IsEqualTo("admin@example.com");
        await Assert.That(saved.EmailConfirmed).IsTrue();
        await Assert.That(saved.LockoutEnabled).IsFalse();
        await Assert.That(await UserManager.HasPasswordAsync(saved)).IsFalse();
        await Assert.That(await UserManager.IsInRoleAsync(saved, SharedGlobals.Roles.Admin)).IsTrue();
    }

    [Test]
    public async Task NewUser_CanSetAPasswordLater()
    {
        var (user, _) = await Service.GetOrCreateAdminAsync("admin@example.com");

        var result = await UserManager.AddPasswordAsync(user!, "A-new-password1");

        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(await UserManager.CheckPasswordAsync(user!, "A-new-password1")).IsTrue();
    }

    [Test]
    public async Task ExistingUser_BecomesAdminAndKeepsTheirPassword()
    {
        var existing = new UserEntity { Email = "user@example.com", UserName = "user@example.com" };
        await UserManager.CreateAsync(existing, "Existing-password1");

        var (user, result) = await Service.GetOrCreateAdminAsync("user@example.com");

        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(user!.Id).IsEqualTo(existing.Id);
        await Assert.That(await UserManager.IsInRoleAsync(user, SharedGlobals.Roles.Admin)).IsTrue();
        await Assert.That(await UserManager.CheckPasswordAsync(user, "Existing-password1")).IsTrue();
    }

    [Test]
    public async Task ExistingAdmin_StaysAdmin()
    {
        await Service.GetOrCreateAdminAsync("admin@example.com");

        var (user, result) = await Service.GetOrCreateAdminAsync("admin@example.com");

        await Assert.That(result.Succeeded).IsTrue();
        await Assert.That(await UserManager.GetRolesAsync(user!)).IsEquivalentTo([SharedGlobals.Roles.Admin]);
    }

    [Test]
    public async Task InvalidUserName_ReturnsTheErrors()
    {
        var (user, result) = await Service.GetOrCreateAdminAsync("not valid\u0001");

        await Assert.That(user).IsNull();
        await Assert.That(result.Succeeded).IsFalse();
        await Assert.That(result.Errors).IsNotEmpty();
    }
}
