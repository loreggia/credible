using Credible.Server.Authentication;
using Credible.Server.Extensions;
using Credible.Server.Infrastructure.Behaviors;
using Credible.Server.Services;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

        var serverAssembly = typeof(Program).Assembly;

        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(serverAssembly);
            options.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddRequestValidation(serverAssembly);

        services.AddTestIdentity();

        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
    }

    protected virtual async Task SendAsync(IRequest request, CancellationToken cancellationToken = default)
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        await mediator.Send(request, cancellationToken);
    }

    protected virtual async Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        var mediator = ServiceProvider.GetRequiredService<IMediator>();
        return await mediator.Send(request, cancellationToken);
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
