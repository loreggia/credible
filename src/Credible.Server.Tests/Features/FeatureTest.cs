using Credible.Server.Authentication;
using Credible.Server.Extensions;
using Credible.Server.Services;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features;

public abstract class FeatureTest : DbContextTest
{
    protected FeatureTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);

        var serverAssembly = typeof(ServerGlobals).Assembly;

        services.AddFeatureHandlers(serverAssembly);
        services.AddValidatorsFromAssembly(serverAssembly);

        services.AddTestIdentity();

        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
    }

    protected virtual void UseAdminUser(Guid? userUid = null)
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseAdminUser(userUid);
    }

    protected virtual void UseNormalUser(Guid? userUid = null)
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseNormalUser(userUid);
    }
}

public abstract class FeatureTest<THandler> : FeatureTest where THandler : notnull
{
    protected FeatureTest(ITestOutputHelper testOutputHelper)
        : base(testOutputHelper)
    {
    }

    protected THandler Handler { get; private set; } = default!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        Handler = ServiceProvider.GetRequiredService<THandler>();
    }
}
