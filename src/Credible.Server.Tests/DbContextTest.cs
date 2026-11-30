using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.ProviderContexts;
using Credible.Server.Encryption;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using TUnit.Core.Interfaces;
using IConfiguration = Microsoft.Extensions.Configuration.IConfiguration;

namespace Credible.Server.Tests;

public abstract class DbContextTest : IAsyncInitializer, IAsyncDisposable
{
    private SqliteConnection _connection = null!;
    private IServiceScope _scope = null!;
    private ServiceProvider _serviceProvider = null!;

    protected ApplicationDbContext DbContext => ServiceProvider.GetRequiredService<ApplicationDbContext>();
    protected IServiceProvider ServiceProvider => _scope.ServiceProvider;

    /// <summary>
    /// Whether changes are written to the audit log, as in the server.
    /// </summary>
    protected virtual bool UseAuditInterceptor => false;

    /// <summary>
    /// The key-encryption key (<see cref="EncryptionOptions.Key"/>) that encrypts the sensitive values, or null to
    /// store them unencrypted, as without the setting.
    /// </summary>
    protected virtual string? EncryptionKey => null;

    /// <summary>
    /// A key for <see cref="EncryptionKey"/>.
    /// </summary>
    protected const string TestEncryptionKey = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";

    public virtual async ValueTask DisposeAsync()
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
            Cache = SqliteCacheMode.Private,
        };
        _connection = new SqliteConnection(csBuilder.ConnectionString);
        await _connection.OpenAsync();

        var configBuilder = new ConfigurationBuilder().AddJsonFile("appsettings.test.json", false, true);
        var configuration = configBuilder.Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        ConfigureServices(services, configuration);
        _serviceProvider = services.BuildServiceProvider();
        _scope = _serviceProvider.CreateScope();

        var dbContext = _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.EnsureCreatedAsync();

        await _scope.ServiceProvider.GetRequiredService<DataKeyRing>().InitializeAsync();
    }

    protected virtual void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        services.AddLogging(options =>
        {
            options.ClearProviders();
            options.AddConfiguration(config.GetSection("Logging"));
            options.AddConsole();
        });
        // the provider context used in production, with its SQLite specific model configuration
        services.AddDbContext<ApplicationDbContext, SqliteDbContext>(
            (sp, options) =>
            {
                options.UseSqlite(_connection);
                options.AddInterceptors(sp.GetRequiredService<EntityInterceptor>());
                if (UseAuditInterceptor)
                {
                    options.AddInterceptors(new AuditInterceptor(sp.GetRequiredService<IClaimsPrincipalAccessor>()));
                }
            }
        );
        services.AddRouting();
        services.AddSingleton<EntityInterceptor>();
        services.AddScoped<IClaimsPrincipalAccessor, TestClaimsPrincipalAccessor>();
        services.AddSingleton<IHttpContextAccessor, TestHttpContextAccessor>();
        services.AddCredibleEncryption();
        services.Configure<EncryptionOptions>(o => o.Key = EncryptionKey);
    }
}
