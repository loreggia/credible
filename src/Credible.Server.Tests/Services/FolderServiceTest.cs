using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

        var name1 = Guid.NewGuid().ToString();
        var name2 = Guid.NewGuid().ToString();
        var name3 = Guid.NewGuid().ToString();

        var folder1 = new FolderEntity { Name = name1 };
        await dbContext.Folders.AddAsync(folder1);
        var folder2 = new FolderEntity { Name = name2 };
        await dbContext.Folders.AddAsync(folder2);

        var folder3 = new FolderEntity { Name = name3, Parent = folder2 };
        await dbContext.Folders.AddAsync(folder3);

        await dbContext.SaveChangesAsync();

        var service = ServiceProvider.GetRequiredService<FolderService>();
        await service.RefreshCacheAsync();
        var result = await service.GetFolderTreeAsync();

        Assert.NotNull(result);
        var children = result!.Children.ToArray();
        Assert.NotEmpty(children);
        Assert.Contains(children, x => x.Name == name1);
        Assert.Contains(children, x => x.Name == name2);
        Assert.DoesNotContain(children, x => x.Name == name3);
        Assert.Contains(children[1].Children, x => x.Name == name3);
    }

    [Fact]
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
        var refreshTasks = Enumerable.Range(0, 5).Select(_ => service.RefreshCacheAsync());
        var getFolderTreeTasks = Enumerable.Range(0, 5).Select(_ => service.GetFolderTreeAsync());

        await Task.WhenAll(refreshTasks.Zip(getFolderTreeTasks).SelectMany(x => new[] { x.First, x.Second }));
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddOpenIddict(options => options.AddCore().UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>());
        services.AddScoped<FolderService>();
    }
}
