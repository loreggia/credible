using Credible.Shared;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Authentication;

/// <summary>
/// Registers the server's own public clients on startup, updating the stored ones so changes to them apply: the admin
/// UI and the CLI's <c>credible login</c>.
/// </summary>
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
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        await ReplaceAsync(manager, CreateUiClient(options.Value), cancellationToken);
        await ReplaceAsync(manager, CreateCliClient(), cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// The admin UI: authorization code with PKCE, as the signed-in user.
    /// </summary>
    public static OpenIddictApplicationDescriptor CreateUiClient(AuthenticationOptions options)
    {
        var authority = options.Authority.TrimEnd('/');
        var uiRedirectUrls = new List<string>(options.UiRedirectUrls)
        {
            // add default UI callback URL
            authority + "/authentication/login-callback",
            // add swagger callback URL
            authority + "/docs/oauth-receiver.html",
            authority + "/docs/",
        };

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

        return descriptor;
    }

    /// <summary>
    /// The CLI's <c>credible login</c>: a developer uses the API as themselves, with their own permissions. In a browser
    /// (authorization code with PKCE, redirected to a port of the CLI's loopback listener) or, without one, with the
    /// device flow. Only the <c>api</c> scope, plus <c>offline_access</c> for the refresh token the CLI keeps.
    /// </summary>
    public static OpenIddictApplicationDescriptor CreateCliClient() =>
        new()
        {
            ClientId = SharedGlobals.CliClientId,
            DisplayName = "Credible CLI",
            RedirectUris = { new Uri(SharedGlobals.CliRedirectUri) },
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.DeviceAuthorization,
                Permissions.Endpoints.Revocation,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.DeviceCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Prefixes.Scope + SharedGlobals.Scopes.Api,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
            ClientType = ClientTypes.Public,
            // the user confirms once that the CLI may act for them; the device flow's verification page asks each time
            ConsentType = ConsentTypes.Explicit,
        };

    private static async Task ReplaceAsync(
        IOpenIddictApplicationManager manager,
        OpenIddictApplicationDescriptor descriptor,
        CancellationToken cancellationToken
    )
    {
        // updated rather than deleted and created: deleting an application deletes its authorizations and tokens too, so
        // every restart would sign out the UI and the logged-in CLIs
        if (await manager.FindByClientIdAsync(descriptor.ClientId!, cancellationToken) is { } existing)
        {
            await manager.UpdateAsync(existing, descriptor, cancellationToken);
        }
        else
        {
            await manager.CreateAsync(descriptor, cancellationToken);
        }
    }
}
