using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Services;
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

    protected override string DataSource => nameof(FolderServiceTest);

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
        var result = await service.GetFolderTreeAsync();

        Assert.NotNull(result);
        Assert.Equal(2, result!.Children.Count);
        Assert.Contains(result.Children, x => x.Name == "folder1");
        Assert.Contains(result.Children, x => x.Name == "folder2");
        Assert.DoesNotContain(result.Children, x => x.Name == "folder3");
        Assert.Contains(result.Children[1].Children, x => x.Name == "folder3");
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddScoped<FolderService>();
    }
}
