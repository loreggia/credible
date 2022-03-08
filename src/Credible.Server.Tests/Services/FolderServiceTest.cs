using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Services;

public class FolderServiceTest : DbContextTest
{
    public FolderServiceTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    [Fact]
    public async Task GetFolderTree()
    {
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var folder1 = new FolderEntity { Name = "folder1" };
        await dbContext.Folders.AddAsync(folder1);
        var folder2 = new FolderEntity { Name = "folder2" };
        await dbContext.Folders.AddAsync(folder2);

        var folder3 = new FolderEntity { Name = "folder3", Parent = folder2 };
        await dbContext.Folders.AddAsync(folder3);

        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<FolderService>();
        await service.RefreshCacheAsync();
        var result = await service.GetFolderTreeAsync();

        Assert.NotNull(result);
        var children = result!.Children.ToArray();
        Assert.Equal(2, children.Length);
        Assert.Contains(children, x => x.Name == "folder1");
        Assert.Contains(children, x => x.Name == "folder2");
        Assert.DoesNotContain(children, x => x.Name == "folder3");
        Assert.Contains(children[1].Children, x => x.Name == "folder3");
    }

    [Fact(Skip = "Causes random build failures")]
    public async Task RefreshCacheParallel()
    {
        // create a large dataset
        var dbContext = ServiceProvider.GetRequiredService<ApplicationDbContext>();
        for (var i = 0; i < 100; i++)
        {
            var folder = new FolderEntity { Name = $"Folder {i}" };
            await dbContext.Folders.AddAsync(folder);
            for (var j = 0; j < 100; j++)
            {
                var permission = new PermissionEntity
                {
                    Folder = folder,
                    Level = PermissionLevel.Read,
                    Type = PermissionType.User,
                    ObjectUid = Guid.NewGuid()
                };
                await dbContext.Permissions.AddAsync(permission);
            }
        }
        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<FolderService>();
        var task1 = service.RefreshCacheAsync();
        var task2 = service.RefreshCacheAsync();

        await Task.WhenAll(task1, task2);
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddOpenIddict(options => options.AddCore().UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>());
        services.AddScoped<FolderService>();
    }
}
