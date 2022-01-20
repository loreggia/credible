using Credible.Server.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests.Services;

public class PermissionServiceTest : DbContextTest
{
    public PermissionServiceTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    protected override string DataSource => nameof(PermissionServiceTest);

    [Fact]
    public async Task GetFolderPermission()
    {
        var service = ServiceProvider.GetRequiredService<IPermissionService>();
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
    }
}
