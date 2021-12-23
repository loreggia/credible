using Credible.Server.DataAccess;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Authentication;

public class RegisterClientStartupService : IHostedService
{
    private readonly IServiceProvider _serviceProvider;

    public RegisterClientStartupService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Database.EnsureCreatedAsync(cancellationToken);

        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        if (await manager.FindByClientIdAsync("Credible.Server", cancellationToken) is { } serverApp)
        {
            await manager.DeleteAsync(serverApp, cancellationToken);
        }

        await manager.CreateAsync(new OpenIddictApplicationDescriptor
        {
            ClientId = "Credible.Server",
            ClientSecret = "7A15D2E7-2440-4F07-909C-CB4C22B6D415",
            DisplayName = "Credible.Server",
            Permissions =
            {
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.ClientCredentials,
                Permissions.Prefixes.Scope + "api"
            },
            Type = ClientTypes.Confidential
        }, cancellationToken);

        if (await manager.FindByClientIdAsync("Credible.Server.UI", cancellationToken) is { } uiApp)
        {
            await manager.DeleteAsync(uiApp, cancellationToken);
        }

        await manager.CreateAsync(new OpenIddictApplicationDescriptor
        {
            ClientId = "Credible.Server.UI",
            DisplayName = "Credible.Server.UI",
            RedirectUris =
            {
                new Uri("https://oauth.pstmn.io/v1/callback"),
                new Uri("https://localhost:5063/authentication/login-callback")
            },
            PostLogoutRedirectUris =
            {
                new Uri("https://localhost:5063/authentication/logout-callback")
            },
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Logout,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Scopes.Email,
                Permissions.Scopes.Profile,
                Permissions.Scopes.Roles,
                Permissions.Prefixes.Scope + "api"
            },
            Type = ClientTypes.Public,
            ConsentType = ConsentTypes.Implicit
        }, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}