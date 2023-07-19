using Credible.Server.DataAccess;
using Credible.Tests.Common.Logging;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Credible.Server.Tests;

public abstract class DbContextTest : IAsyncLifetime
{
    protected readonly ITestOutputHelper _testOutputHelper;
    private SqliteConnection _connection = null!;
    private IServiceScope _scope = null!;
    private ServiceProvider _serviceProvider = null!;

    protected DbContextTest(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
    }

    protected ApplicationDbContext DbContext => ServiceProvider.GetRequiredService<ApplicationDbContext>();
    protected IServiceProvider ServiceProvider => _scope.ServiceProvider;

    public virtual async Task DisposeAsync()
    {
        await _connection.DisposeAsync();
        _scope.Dispose();
        await _serviceProvider.DisposeAsync();
    }

    public virtual async Task InitializeAsync()
    {
        var csBuilder = new SqliteConnectionStringBuilder
        {
            DataSource = Guid.NewGuid().ToString(),
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Private
        };
        _connection = new SqliteConnection(csBuilder.ConnectionString);
        await _connection.OpenAsync();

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
        await dbContext.Database.EnsureCreatedAsync();

        loggingConfiguration.SetLevel(LogLevel.Warning, "Microsoft.EntityFrameworkCore.Database.Command");
        //loggingConfiguration.SetLevel(LogLevel.Information, "Microsoft.EntityFrameworkCore.Database.Command");
    }

    protected virtual void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        services.AddLogging(options =>
        {
            options.ClearProviders();
            options.AddConfiguration(config.GetSection("Logging"));
            options.AddXUnit(_testOutputHelper);
        });
        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.UseSqlite(_connection);
            options.AddInterceptors(sp.GetRequiredService<EntityInterceptor>());
        });
        services.AddSingleton<EntityInterceptor>();
        services.AddTestClaimsPrincipalAccessor();
    }
}
