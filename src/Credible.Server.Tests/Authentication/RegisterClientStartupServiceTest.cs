using Credible.Server.Authentication;
using Credible.Shared;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Tests.Authentication;

/// <summary>
/// The server's own clients as OpenIddict stores and checks them, in particular the CLI's loopback redirect.
/// </summary>
public class RegisterClientStartupServiceTest
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _services = null!;

    [Before(Test)]
    public async Task StartAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ClientDbContext>(options =>
        {
            options.UseSqlite(_connection);
            options.UseOpenIddict();
        });
        services
            .AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore().UseDbContext<ClientDbContext>();
                options.ReplaceApplicationManager(typeof(LoopbackRedirectApplicationManager<>));
            });
        services.AddSingleton(
            Options.Create(new AuthenticationOptions { Authority = "https://credible.test/", UiRedirectUrls = [] })
        );
        _services = services.BuildServiceProvider();

        await using var scope = _services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ClientDbContext>().Database.EnsureCreatedAsync();
    }

    [After(Test)]
    public async Task StopAsync()
    {
        await _services.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task CliClient_IsAPublicClient_WithPkceTheDeviceFlowAndRevocation()
    {
        await new RegisterClientStartupService(_services).StartAsync(CancellationToken.None);

        await using var scope = _services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var client = await manager.FindByClientIdAsync(SharedGlobals.CliClientId);

        await Assert.That(client).IsNotNull();
        await Assert.That(await manager.HasClientTypeAsync(client!, ClientTypes.Public)).IsTrue();
        await Assert.That(await manager.HasConsentTypeAsync(client!, ConsentTypes.Explicit)).IsTrue();
        await Assert
            .That(await manager.HasRequirementAsync(client!, Requirements.Features.ProofKeyForCodeExchange))
            .IsTrue();
        foreach (
            var permission in new[]
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.DeviceAuthorization,
                Permissions.Endpoints.Revocation,
                Permissions.Endpoints.Token,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.DeviceCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.Prefixes.Scope + SharedGlobals.Scopes.Api,
            }
        )
        {
            await Assert.That(await manager.HasPermissionAsync(client!, permission)).IsTrue();
        }

        // no admin API and no client credentials: it acts as the signed-in user
        await Assert
            .That(await manager.HasPermissionAsync(client!, Permissions.Prefixes.Scope + SharedGlobals.Scopes.Admin))
            .IsFalse();
        await Assert
            .That(await manager.HasPermissionAsync(client!, Permissions.GrantTypes.ClientCredentials))
            .IsFalse();
    }

    [Test]
    [Arguments("http://127.0.0.1/callback", true)]
    // the CLI listens on a free port, which RFC 8252 lets the server ignore for loopback addresses
    [Arguments("http://127.0.0.1:49152/callback", true)]
    [Arguments("http://127.0.0.1:8080/other", false)]
    [Arguments("http://credible.example.com:49152/callback", false)]
    [Arguments("https://127.0.0.1:49152/callback", false)]
    [Arguments("http://127.0.0.1:49152/callback?x=1", false)]
    [Arguments("http://localhost:49152/callback", false)]
    [Arguments("http://user@127.0.0.1:49152/callback", false)]
    public async Task CliClient_AcceptsAnyPortOnItsLoopbackRedirect(string redirectUri, bool valid)
    {
        await new RegisterClientStartupService(_services).StartAsync(CancellationToken.None);

        await using var scope = _services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var client = await manager.FindByClientIdAsync(SharedGlobals.CliClientId);

        await Assert.That(await manager.ValidateRedirectUriAsync(client!, redirectUri)).IsEqualTo(valid);
    }

    [Test]
    public async Task UiClient_NeedsTheRegisteredPort_OnALoopbackRedirect()
    {
        // e.g. a development server on 127.0.0.1
        await using var scope = _services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var client = await manager.CreateAsync(
            new OpenIddictApplicationDescriptor
            {
                ClientId = SharedGlobals.UiClientId,
                RedirectUris = { new Uri("http://127.0.0.1:5000/authentication/login-callback") },
            }
        );

        await Assert
            .That(await manager.ValidateRedirectUriAsync(client, "http://127.0.0.1:5000/authentication/login-callback"))
            .IsTrue();
        await Assert
            .That(
                await manager.ValidateRedirectUriAsync(client, "http://127.0.0.1:49152/authentication/login-callback")
            )
            .IsFalse();
    }

    [Test]
    public async Task Restart_KeepsTheClientsAndTheirAuthorizations()
    {
        await new RegisterClientStartupService(_services).StartAsync(CancellationToken.None);
        string clientId;
        await using (var scope = _services.CreateAsyncScope())
        {
            var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            var client = await applications.FindByClientIdAsync(SharedGlobals.CliClientId);
            clientId = (await applications.GetIdAsync(client!))!;
            await scope
                .ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>()
                .CreateAsync(
                    new OpenIddictAuthorizationDescriptor
                    {
                        ApplicationId = clientId,
                        Subject = "user",
                        Status = Statuses.Valid,
                        Type = AuthorizationTypes.Permanent,
                    }
                );
        }

        await new RegisterClientStartupService(_services).StartAsync(CancellationToken.None);

        await using (var scope = _services.CreateAsyncScope())
        {
            var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
            await Assert.That(await applications.CountAsync()).IsEqualTo(2);
            var client = await applications.FindByClientIdAsync(SharedGlobals.CliClientId);
            await Assert.That(await applications.GetIdAsync(client!)).IsEqualTo(clientId);

            var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
            await Assert.That(await authorizations.FindByApplicationIdAsync(clientId).CountAsync()).IsEqualTo(1);
        }
    }

    private sealed class ClientDbContext(DbContextOptions<ClientDbContext> options) : DbContext(options);
}
