using Credible.Server.DataAccess;
using Credible.Tests.Common.Logging;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;
using Xunit.Abstractions;

namespace Credible.Server.Tests;

public abstract class DbContextTest : IAsyncLifetime
{
    private readonly ITestOutputHelper _testOutputHelper;
    private IServiceScope _scope = null!;
    private ServiceProvider _serviceProvider = null!;

    protected DbContextTest(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
    }

    protected abstract string DataSource { get; }
    protected IServiceProvider ServiceProvider => _scope.ServiceProvider;

    public async Task DisposeAsync()
    {
        _scope.Dispose();
        await _serviceProvider.DisposeAsync();
    }

    public virtual async Task InitializeAsync()
    {
        var loggingConfiguration = new LoggingConfigurationProvider();
        var configBuilder = new ConfigurationBuilder()
            .AddJsonFile("appsettings.test.json", false, true)
            .AddLoggingConfiguration(loggingConfiguration);
        var configuration = configBuilder.Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<ILoggingConfigurationProvider>(loggingConfiguration);
        ConfigureServices(services, configuration);
        _serviceProvider = services.BuildServiceProvider();
        _scope = _serviceProvider.CreateScope();

        loggingConfiguration.SetLevel(LogLevel.Error, "Microsoft.EntityFrameworkCore.Database.Command");
        var dbContext = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.OpenConnectionAsync();
        await dbContext.Database.EnsureCreatedAsync();

        loggingConfiguration.SetLevel(LogLevel.Information, "Microsoft.EntityFrameworkCore.Database.Command");
    }

    protected virtual void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        services.AddLogging(options =>
        {
            options.ClearProviders();
            options.AddConfiguration(config.GetSection("Logging"));
            options.AddXUnit(_testOutputHelper);
        });
        services.AddDbContext<ApplicationDbContext>(options =>
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = DataSource,
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared
            };
            options.UseSqlite(builder.ConnectionString);
        });
        services.AddTestClaimsPrincipalAccessor();
    }
}
