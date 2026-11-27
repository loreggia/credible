using Credible.Server.Authentication;
using Credible.Server.Extensions;
using Credible.Server.Services;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Features;

public abstract class FeatureTest : DbContextTest
{
    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);

        var serverAssembly = typeof(ServerGlobals).Assembly;

        services.AddFeatureHandlers(serverAssembly);
        services.AddValidatorsFromAssembly(serverAssembly);
        services.AddRouting();

        services.AddTestIdentity();
        services.AddSingleton<LinkGenerator, TestLinkGenerator>();
        services.AddSingleton<TestEmailSender>();
        services.AddSingleton<IEmailSender>(sp => sp.GetRequiredService<TestEmailSender>());

        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
    }

    protected TestEmailSender EmailSender => ServiceProvider.GetRequiredService<TestEmailSender>();

    protected virtual void UseAdminUser(Guid? userUid = null)
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseAdminUser(userUid);
    }

    protected virtual void UseNormalUser(Guid? userUid = null)
    {
        var claimsPrincipalAccessor = (TestClaimsPrincipalAccessor)
            ServiceProvider.GetRequiredService<IClaimsPrincipalAccessor>();
        claimsPrincipalAccessor.UseNormalUser(userUid);
    }
}

public abstract class FeatureTest<THandler> : FeatureTest
    where THandler : notnull
{
    protected THandler Handler { get; private set; } = default!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        Handler = ServiceProvider.GetRequiredService<THandler>();
    }
}
