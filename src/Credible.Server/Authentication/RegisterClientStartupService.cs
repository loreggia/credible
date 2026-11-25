using Credible.Shared;
using Microsoft.Extensions.Options;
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

        var options = scope.ServiceProvider.GetRequiredService<IOptions<AuthenticationOptions>>();
        var authority = options.Value.Authority.TrimEnd('/');
        var uiRedirectUrls = new List<string>(options.Value.UiRedirectUrls)
        {
            // add default UI callback URL
            authority + "/authentication/login-callback",
            // add swagger callback URL
            authority + "/docs/oauth-receiver.html",
            authority + "/docs/",
        };

        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        if (await manager.FindByClientIdAsync(SharedGlobals.UiClientId, cancellationToken) is { } uiApp)
        {
            await manager.DeleteAsync(uiApp, cancellationToken);
        }

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = SharedGlobals.UiClientId,
            DisplayName = "Credible UI",
            PostLogoutRedirectUris = { new Uri(authority + "/authentication/logout-callback") },
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.EndSession,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Scopes.Email,
                Permissions.Scopes.Profile,
                Permissions.Scopes.Roles,
                Permissions.Prefixes.Scope + SharedGlobals.Scopes.Admin,
                Permissions.Prefixes.Scope + SharedGlobals.Scopes.Api,
            },
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Implicit,
        };

        foreach (var url in uiRedirectUrls)
        {
            descriptor.RedirectUris.Add(new Uri(url));
        }

        await manager.CreateAsync(descriptor, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
