using System.Security.Claims;
using System.Text.Json;
using Credible.Server.Authentication;
using Credible.Server.Features.Clients;
using Credible.Shared.Authentication;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Tests.Authentication;

/// <summary>
/// Client authentication at the token endpoint through OpenIddict's real pipeline: client assertions signed with the
/// client's key (<see cref="ClientAssertion"/>, as the CLI sends them) against the keys stored by
/// <see cref="ClientKeys"/>, with <see cref="ClientKeyAuthentication"/>.
/// </summary>
public class ClientKeyAuthenticationTest
{
    private const string Issuer = "https://credible.test/";

    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private SqliteConnection _connection = null!;

    [Before(Test)]
    public async Task StartAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        builder.Services.AddDbContext<TokenDbContext>(options =>
        {
            options.UseSqlite(_connection);
            options.UseOpenIddict();
        });
        builder
            .Services.AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<TokenDbContext>())
            .AddServer(options =>
            {
                options.SetIssuer(Issuer);
                options.SetTokenEndpointUris("/connect/token");
                options.AllowClientCredentialsFlow();
                options.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
                options.UseClientKeyAuthentication();
                options.UseAspNetCore().DisableTransportSecurityRequirement().EnableTokenEndpointPassthrough();
            });

        _app = builder.Build();
        _app.MapPost("/connect/token", (HttpContext context) =>
        {
            var request = context.GetOpenIddictServerRequest()!;
            var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            identity.AddClaim(new Claim(Claims.Subject, request.ClientId!));
            return Results.SignIn(
                new ClaimsPrincipal(identity),
                authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme
            );
        });
        await _app.StartAsync();

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<TokenDbContext>().Database.EnsureCreatedAsync();
        }

        _client = _app.GetTestClient();
    }

    [After(Test)]
    public async Task StopAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Test]
    public async Task ValidAssertion_GetsAToken()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync("client", Assertion(key, "client"));

        await Assert.That(response.Error).IsNull();
        await Assert.That(response.AccessToken).IsNotNullOrEmpty();
    }

    [Test]
    public async Task RsaKey_GetsAToken()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        using var key = ClientKey.ImportPem(rsa.ExportPkcs8PrivateKeyPem());
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync("client", Assertion(key, "client"));

        await Assert.That(response.AccessToken).IsNotNullOrEmpty();
    }

    [Test]
    public async Task AudienceWithoutTrailingSlash_GetsAToken()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync("client", Assertion(key, "client", audience: Issuer.TrimEnd('/')));

        await Assert.That(response.AccessToken).IsNotNullOrEmpty();
    }

    [Test]
    public async Task ReplayedAssertion_IsRefused()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);
        var assertion = Assertion(key, "client");

        var first = await RequestTokenAsync("client", assertion);
        var second = await RequestTokenAsync("client", assertion);

        await Assert.That(first.AccessToken).IsNotNullOrEmpty();
        await Assert.That(second.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(second.ErrorDescription).Contains("already used");
    }

    [Test]
    public async Task ExpiredAssertion_IsRefused()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync(
            "client",
            ClientAssertion.Create(key, "client", Issuer, DateTimeOffset.UtcNow.AddMinutes(-30))
        );

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
    }

    [Test]
    public async Task LongLivedAssertion_IsRefused()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync(
            "client",
            ClientAssertion.Create(key, "client", Issuer, DateTimeOffset.UtcNow, TimeSpan.FromHours(1))
        );

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("must expire within");
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task AssertionWithinTheMaxLifetime_IsAccepted()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync(
            "client",
            ClientAssertion.Create(key, "client", Issuer, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(9))
        );

        await Assert.That(response.AccessToken).IsNotNull();
    }

    [Test]
    public async Task ReplayedAssertion_AtTheSameTime_IsAcceptedOnce()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);
        var assertion = Assertion(key, "client");

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RequestTokenAsync("client", assertion)));

        await Assert.That(responses.Count(r => r.AccessToken != null)).IsEqualTo(1);
        await Assert
            .That(responses.Where(r => r.AccessToken == null).Select(r => r.Error ?? "").Distinct().ToList())
            .IsEquivalentTo([Errors.InvalidClient]);
    }

    [Test]
    public async Task WrongAudience_IsRefused()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync(
            "client",
            Assertion(key, "client", audience: "https://other.test/connect/token")
        );

        await Assert.That(response.Error).IsNotNull();
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task WrongKey_IsRefused()
    {
        using var key = ClientKey.Generate();
        using var otherKey = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await RequestTokenAsync("client", Assertion(otherKey, "client"));

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
    }

    [Test]
    public async Task AnotherClientsAssertion_IsRefused()
    {
        using var key = ClientKey.Generate();
        using var otherKey = ClientKey.Generate();
        await CreateClientAsync("client", key);
        await CreateClientAsync("other", otherKey);

        // signed by the other client, for its own client ID, but sent as this client
        var response = await RequestTokenAsync("client", Assertion(otherKey, "other"));

        await Assert.That(response.Error).IsNotNull();
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task AssertionWithoutJti_IsRefused()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);
        var assertion = new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                TokenType = ClientAssertion.TokenType,
                Issuer = "client",
                Audience = Issuer,
                Expires = DateTime.UtcNow.AddMinutes(2),
                Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = "client" },
                SigningCredentials = key.CreateSigningCredentials(),
            }
        );

        var response = await RequestTokenAsync("client", assertion);

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("jti");
    }

    [Test]
    public async Task Secret_IsRefused_EvenWhenOneIsStored()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key, secret: "s3cret");

        var response = await SendAsync(
            new Dictionary<string, string>
            {
                [Parameters.GrantType] = GrantTypes.ClientCredentials,
                [Parameters.ClientId] = "client",
                [Parameters.ClientSecret] = "s3cret",
            }
        );

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("client_secret_post");
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task NoCredentials_AreRefused()
    {
        using var key = ClientKey.Generate();
        await CreateClientAsync("client", key);

        var response = await SendAsync(
            new Dictionary<string, string>
            {
                [Parameters.GrantType] = GrantTypes.ClientCredentials,
                [Parameters.ClientId] = "client",
            }
        );

        await Assert.That(response.Error).IsNotNull();
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task Rotation_BothKeysWork_UntilTheOldOneIsRemoved()
    {
        using var oldKey = ClientKey.Generate();
        using var newKey = ClientKey.Generate();
        await CreateClientAsync("client", oldKey);
        await ChangeClientAsync("client", d => ClientKeys.AddKey(d, newKey, DateTimeOffset.UtcNow));

        await Assert.That((await RequestTokenAsync("client", Assertion(oldKey, "client"))).AccessToken).IsNotNull();
        await Assert.That((await RequestTokenAsync("client", Assertion(newKey, "client"))).AccessToken).IsNotNull();

        await ChangeClientAsync("client", d => ClientKeys.RemoveKey(d, oldKey.Thumbprint));

        await Assert
            .That((await RequestTokenAsync("client", Assertion(oldKey, "client"))).Error)
            .IsEqualTo(Errors.InvalidClient);
        await Assert.That((await RequestTokenAsync("client", Assertion(newKey, "client"))).AccessToken).IsNotNull();
    }

    [Test]
    public async Task Discovery_ListsOnlyPrivateKeyJwt()
    {
        var json = await _client.GetStringAsync("/.well-known/openid-configuration");
        using var document = JsonDocument.Parse(json);

        var methods = document
            .RootElement.GetProperty("token_endpoint_auth_methods_supported")
            .EnumerateArray()
            .Select(e => e.GetString()!)
            .ToList();
        await Assert.That(methods).IsEquivalentTo([ClientAuthenticationMethods.PrivateKeyJwt]);
        await Assert.That(document.RootElement.GetProperty("issuer").GetString()).IsEqualTo(Issuer);
    }

    private static string Assertion(ClientKey key, string clientId, string audience = Issuer)
    {
        return ClientAssertion.Create(key, clientId, audience, DateTimeOffset.UtcNow);
    }

    private async Task CreateClientAsync(string clientId, ClientKey key, string? secret = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientSecret = secret,
            ClientType = ClientTypes.Confidential,
            Permissions = { Permissions.Endpoints.Token, Permissions.GrantTypes.ClientCredentials },
        };
        ClientKeys.AddKey(descriptor, key, DateTimeOffset.UtcNow);
        await manager.CreateAsync(descriptor);
    }

    private async Task ChangeClientAsync(string clientId, Action<OpenIddictApplicationDescriptor> change)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        var application = await manager.FindByClientIdAsync(clientId);
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application!);
        change(descriptor);
        await manager.UpdateAsync(application!, descriptor);
    }

    private Task<OpenIddictResponse> RequestTokenAsync(string clientId, string assertion)
    {
        return SendAsync(
            new Dictionary<string, string>
            {
                [Parameters.GrantType] = GrantTypes.ClientCredentials,
                [Parameters.ClientId] = clientId,
                [Parameters.ClientAssertionType] = ClientAssertion.AssertionType,
                [Parameters.ClientAssertion] = assertion,
            }
        );
    }

    private async Task<OpenIddictResponse> SendAsync(Dictionary<string, string> parameters)
    {
        using var response = await _client.PostAsync("/connect/token", new FormUrlEncodedContent(parameters));
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<OpenIddictResponse>(json)!;
    }

    private sealed class TokenDbContext(DbContextOptions<TokenDbContext> options) : DbContext(options);
}
