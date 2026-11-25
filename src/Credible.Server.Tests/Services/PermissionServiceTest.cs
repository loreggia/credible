using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Services;

public class PermissionServiceTest : DbContextTest
{
    [Test]
    public async Task GetFolderPermission_Admin()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseAdminUser();
        var folder = new FolderEntity { Name = "folder" };
        await dbContext.Folders.AddAsync(folder);
        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<IPermissionService>();
        var permission = await service.GetFolderPermissionAsync(folder.Uid);

        await Assert.That(permission).IsEqualTo(PermissionLevel.Write);
    }

    [Test]
    public async Task GetFolderPermission_Deny()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseNormalUser();
        var folder = new FolderEntity { Name = "folder" };
        await dbContext.Folders.AddAsync(folder);
        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<IPermissionService>();
        var permission = await service.GetFolderPermissionAsync(folder.Uid);

        await Assert.That(permission).IsEqualTo(PermissionLevel.Deny);
    }

    [Test]
    public async Task GetFolderPermission_User()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseNormalUser();
        var user = new UserEntity { Email = "user@test", Uid = claimsPrincipalAccessor.UserUid };
        var folder = new FolderEntity
        {
            Name = "folder",
            Permissions =
            {
                new PermissionEntity
                {
                    ObjectUid = user.Uid,
                    Type = PermissionType.User,
                    Level = PermissionLevel.Read,
                },
            },
        };
        await dbContext.Folders.AddAsync(folder);
        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<IPermissionService>();
        var permission = await service.GetFolderPermissionAsync(folder.Uid);

        await Assert.That(permission).IsEqualTo(PermissionLevel.Read);
    }

    [Test]
    public async Task GetFolderPermission_UserGroup()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseNormalUser();
        var user = new UserEntity { Email = "user@test", Uid = claimsPrincipalAccessor.UserUid };
        await dbContext.Users.AddAsync(user);
        var userGroup = new UserGroupEntity { Name = "user-group", Users = { user } };
        await dbContext.UserGroups.AddAsync(userGroup);
        var folder = new FolderEntity
        {
            Name = "folder",
            Permissions =
            {
                new PermissionEntity
                {
                    ObjectUid = userGroup.Uid,
                    Type = PermissionType.UserGroup,
                    Level = PermissionLevel.Write,
                },
            },
        };
        await dbContext.Folders.AddAsync(folder);
        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<IPermissionService>();
        var permission = await service.GetFolderPermissionAsync(folder.Uid);

        await Assert.That(permission).IsEqualTo(PermissionLevel.Write);
    }

    [Test]
    public async Task GetFolderPermission_UserUserGroup()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseNormalUser();
        var user = new UserEntity { Email = "user@test", Uid = claimsPrincipalAccessor.UserUid };
        await dbContext.Users.AddAsync(user);
        var userGroup = new UserGroupEntity { Name = "user-group", Users = { user } };
        await dbContext.UserGroups.AddAsync(userGroup);
        var folder = new FolderEntity
        {
            Name = "folder",
            Permissions =
            {
                new PermissionEntity
                {
                    ObjectUid = user.Uid,
                    Type = PermissionType.User,
                    Level = PermissionLevel.Read,
                },
                new PermissionEntity
                {
                    ObjectUid = userGroup.Uid,
                    Type = PermissionType.UserGroup,
                    Level = PermissionLevel.Write,
                },
            },
        };
        await dbContext.Folders.AddAsync(folder);
        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<IPermissionService>();
        var permission = await service.GetFolderPermissionAsync(folder.Uid);

        await Assert.That(permission).IsEqualTo(PermissionLevel.Write);
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddOpenIddict(options =>
            options.AddCore().UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>()
        );
        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
    }
}
