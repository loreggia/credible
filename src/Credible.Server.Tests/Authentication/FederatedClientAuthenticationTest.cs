using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Credible.Server.Authentication;
using Credible.Server.Authentication.Federation;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.DataAccess.ProviderContexts;
using Credible.Server.Features.Clients;
using Credible.Shared.Authentication;
using Credible.Shared.Models.Clients;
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
/// Workload identity federation at the token endpoint through OpenIddict's real pipeline: CI id tokens of a fake issuer
/// (its discovery document and keys served by <see cref="FakeIssuer"/>) as client assertions, checked by
/// <see cref="FederatedClientAuthentication"/> against the clients' federated credentials, next to key assertions.
/// </summary>
public class FederatedClientAuthenticationTest
{
    private const string ServerIssuer = "https://credible.test/";
    private const string CiIssuer = "https://ci.test";
    private const string DownIssuer = "https://down.test";

    // like Azure DevOps connections created now: the Entra ID tenant's issuer, with a path
    private const string EntraIssuer = "https://login.test/11111111-2222-3333-4444-555555555555/v2.0";
    private const string Audience = "https://credible.test/";
    private const string Subject = "repo:org/repo:ref:refs/heads/main";

    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private SqliteConnection _connection = null!;
    private FakeIssuer _issuer = null!;
    private TestTimeProvider _time = null!;

    [Before(Test)]
    public async Task StartAsync()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        await _connection.OpenAsync();
        _issuer = new FakeIssuer();
        _time = new TestTimeProvider();

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        builder.Services.AddDbContext<ApplicationDbContext, SqliteDbContext>(options =>
        {
            options.UseSqlite(_connection);
            options.UseOpenIddict();
        });
        builder.Services.Configure<AuthenticationOptions>(options =>
        {
            options.Authority = ServerIssuer;
            options.FederatedIssuers["Test"] = CiIssuer;
            options.FederatedIssuers["TestOrgs"] = $"{CiIssuer}/orgs/*";
            options.FederatedIssuers["Down"] = DownIssuer;
            options.FederatedIssuers["Entra"] = EntraIssuer;
            // a disabled default
            options.FederatedIssuers["GitHub"] = "";
        });
        builder
            .Services.AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>())
            .AddServer(options =>
            {
                options.SetIssuer(ServerIssuer);
                options.SetTokenEndpointUris("/connect/token");
                options.AllowClientCredentialsFlow();
                options.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
                options.UseClientKeyAuthentication();
                options.UseFederatedClientAuthentication();
                options.UseAspNetCore().DisableTransportSecurityRequirement().EnableTokenEndpointPassthrough();
            });
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder
            .Services.AddHttpClient(FederatedIssuerKeys.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => _issuer);

        _app = builder.Build();
        _app.MapPost("/connect/token", (HttpContext context) =>
        {
            var request = context.GetOpenIddictServerRequest()!;
            if (request["refuse"] is not null)
            {
                // like the authorization controller refusing an authenticated client
                return Results.Forbid(authenticationSchemes: [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
            }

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
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.EnsureCreatedAsync();
        }

        _client = _app.GetTestClient();
    }

    [After(Test)]
    public async Task StopAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
        await _connection.DisposeAsync();
        _issuer.Dispose();
    }

    [Test]
    public async Task MatchingToken_GetsAToken_AndRecordsTheUse()
    {
        await CreateClientAsync("client");
        var credential = await AddCredentialAsync("client", Subject);

        var response = await RequestTokenAsync("client", _issuer.CreateToken(Subject));

        await Assert.That(response.Error).IsNull();
        await Assert.That(response.AccessToken).IsNotNullOrEmpty();

        await using var scope = _app.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var stored = await dbContext.FederatedCredentials.AsNoTracking().SingleAsync(c => c.Id == credential.Id);
        await Assert.That(stored.LastUsedAt).IsNotNull();
        var audit = await dbContext.Audit.AsNoTracking().SingleAsync(a => a.Table == "FederatedCredential");
        await Assert.That(audit.Type).IsEqualTo("Login");
        await Assert.That(audit.UserId).IsEqualTo("client");
        await Assert.That(audit.NewValues).Contains(Subject);
    }

    [Test]
    public async Task SameToken_CanBeUsedAgain_UntilItExpires()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);
        var token = _issuer.CreateToken(Subject);

        var first = await RequestTokenAsync("client", token);
        var second = await RequestTokenAsync("client", token);

        await Assert.That(first.AccessToken).IsNotNullOrEmpty();
        await Assert.That(second.AccessToken).IsNotNullOrEmpty();
    }

    [Test]
    public async Task KeyAssertions_StillWork_AndAreStillSingleUse()
    {
        using var key = await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);
        var assertion = ClientAssertion.Create(key, "client", ServerIssuer, DateTimeOffset.UtcNow);

        var first = await RequestTokenAsync("client", assertion);
        var second = await RequestTokenAsync("client", assertion);

        await Assert.That(first.AccessToken).IsNotNullOrEmpty();
        await Assert.That(second.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(second.ErrorDescription).Contains("already used");
    }

    [Test]
    public async Task AzureDevOpsTokenOfTheEntraIssuer_GetsAToken()
    {
        // the issuer and subject identifier as a service connection's Edit page shows them
        const string subject = "/eid1/c/pub/t/dGVuYW50LWlkLWJhc2U2NA/a/YXBwLWlkLWJhc2U2NA/sc/org-id/connection-id";
        // Entra ID writes the application ID of api://AzureADTokenExchange in the token
        const string audience = "fb60f99c-7a34-4190-8149-302f77469936";
        await CreateClientAsync("client");
        await AddCredentialAsync("client", subject, issuer: EntraIssuer, audience: audience);

        var response = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(subject, issuer: EntraIssuer, audience: audience)
        );
        var otherConnection = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(
                subject[..^"connection-id".Length] + "other-id",
                issuer: EntraIssuer,
                audience: audience
            )
        );

        await Assert.That(response.Error).IsNull();
        await Assert.That(response.AccessToken).IsNotNullOrEmpty();
        await Assert.That(otherConnection.Error).IsEqualTo(Errors.InvalidClient);
    }

    [Test]
    public async Task BitbucketToken_MatchesTheRepository_AndTheBranchCondition()
    {
        // a Bitbucket workspace's issuer (allowed by default), and a subject that ends with the step's UUID
        const string issuer = "https://api.bitbucket.org/2.0/workspaces/acme/pipelines-config/identity/oidc";
        const string repository = "{1de489be-ce6a-42a0-a8c8-eadbf1174ac7}";
        await CreateClientAsync("client");
        await AddCredentialAsync(
            "client",
            $"{repository}:*",
            new Dictionary<string, string> { ["branchName"] = "main" },
            issuer: issuer
        );

        string Token(string branch) =>
            _issuer.CreateToken(
                $"{repository}:{{{Guid.NewGuid()}}}",
                issuer: issuer,
                claims: new Dictionary<string, object> { ["repositoryUuid"] = repository, ["branchName"] = branch }
            );

        var main = await RequestTokenAsync("client", Token("main"));
        var feature = await RequestTokenAsync("client", Token("feature"));

        await Assert.That(main.AccessToken).IsNotNullOrEmpty();
        await Assert.That(feature.Error).IsEqualTo(Errors.InvalidClient);
    }

    [Test]
    public async Task KeyAssertion_CantPassItselfOffAsFederated()
    {
        // a key assertion's claims are the client's to choose: no claim may exempt it from the replay checks
        using var key = await CreateClientAsync("client");
        var now = DateTimeOffset.UtcNow;
        var assertion = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(
            new SecurityTokenDescriptor
            {
                TokenType = ClientAssertion.TokenType,
                Issuer = "client",
                Audience = ServerIssuer,
                IssuedAt = now.UtcDateTime,
                Expires = now.AddDays(365).UtcDateTime,
                Claims = new Dictionary<string, object>
                {
                    [JwtRegisteredClaimNames.Sub] = "client",
                    [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
                    ["credible_federated_credential"] = "x",
                    ["credible:federated_use"] = "x",
                },
                SigningCredentials = key.CreateSigningCredentials(),
            }
        );

        var response = await RequestTokenAsync("client", assertion);

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task RefusedTokenRequest_IsntRecordedAsALogin()
    {
        await CreateClientAsync("client");
        var credential = await AddCredentialAsync("client", Subject);

        // refused by the token endpoint after the client authenticated
        var response = await RequestTokenAsync("client", _issuer.CreateToken(Subject), refuse: true);

        await Assert.That(response.Error).IsNotNull();
        await using var scope = _app.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var stored = await dbContext.FederatedCredentials.AsNoTracking().SingleAsync(c => c.Id == credential.Id);
        await Assert.That(stored.LastUsedAt).IsNull();
        await Assert.That(await dbContext.Audit.AnyAsync(a => a.Type == "Login")).IsFalse();
    }

    [Test]
    [Arguments("repo:org/repo:ref:refs/heads/*", "repo:org/repo:ref:refs/heads/feature/x")]
    [Arguments("repo:org/*:environment:prod", "repo:org/api:environment:prod")]
    [Arguments(Subject, Subject)]
    public async Task SubjectPattern_Matches(string pattern, string subject)
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", pattern);

        var response = await RequestTokenAsync("client", _issuer.CreateToken(subject));

        await Assert.That(response.AccessToken).IsNotNullOrEmpty();
    }

    [Test]
    [Arguments(Subject, "repo:org/repo:ref:refs/heads/dev")]
    [Arguments(Subject, "REPO:ORG/REPO:REF:REFS/HEADS/MAIN")]
    [Arguments("repo:org/repo:ref:refs/heads/*", "repo:org/other:ref:refs/heads/main")]
    [Arguments("repo:org/repo:*", "xrepo:org/repo:pull_request")]
    public async Task OtherSubject_IsRefused(string pattern, string subject)
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", pattern);

        var response = await RequestTokenAsync("client", _issuer.CreateToken(subject));

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task ClaimConditions_MustAllMatch_ArraysByAnyValue()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync(
            "client",
            subject: null,
            conditions: new Dictionary<string, string> { ["repository"] = "org/repo", ["groups"] = "deploy*" }
        );

        var matching = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(
                "anything",
                claims: new Dictionary<string, object>
                {
                    ["repository"] = "org/repo",
                    ["groups"] = new[] { "build", "deployers" },
                }
            )
        );
        var missingClaim = await RequestTokenAsync(
            "client",
            _issuer.CreateToken("anything", claims: new Dictionary<string, object> { ["repository"] = "org/repo" })
        );
        var otherValue = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(
                "anything",
                claims: new Dictionary<string, object> { ["repository"] = "org/other", ["groups"] = "deploy" }
            )
        );

        await Assert.That(matching.AccessToken).IsNotNullOrEmpty();
        await Assert.That(missingClaim.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(otherValue.Error).IsEqualTo(Errors.InvalidClient);
    }

    [Test]
    public async Task IssuerThatIsNotAllowed_IsRefused()
    {
        using var other = new FakeIssuer();
        await CreateClientAsync("client");

        var response = await RequestTokenAsync("client", other.CreateToken(Subject, issuer: "https://evil.test"));

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("issuer isn't trusted");
    }

    [Test]
    public async Task DisabledDefaultIssuer_IsRefused()
    {
        await CreateClientAsync("client");

        var response = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(Subject, issuer: "https://token.actions.githubusercontent.com")
        );

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("issuer isn't trusted");
    }

    [Test]
    public async Task IssuerWildcard_MatchesOneSegment()
    {
        await CreateClientAsync("client");
        var orgIssuer = $"{CiIssuer}/orgs/1234";
        await AddCredentialAsync("client", Subject, issuer: orgIssuer);

        var matching = await RequestTokenAsync("client", _issuer.CreateToken(Subject, issuer: orgIssuer));
        var deeper = await RequestTokenAsync("client", _issuer.CreateToken(Subject, issuer: $"{CiIssuer}/orgs/1234/x"));

        await Assert.That(matching.AccessToken).IsNotNullOrEmpty();
        await Assert.That(deeper.ErrorDescription).Contains("issuer isn't trusted");
    }

    [Test]
    public async Task ClientWithoutCredentialForTheIssuer_IsRefused()
    {
        await CreateClientAsync("client");
        await CreateClientAsync("other");
        await AddCredentialAsync("other", Subject);

        var response = await RequestTokenAsync("client", _issuer.CreateToken(Subject));

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task WrongAudience_IsRefused()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);

        var response = await RequestTokenAsync("client", _issuer.CreateToken(Subject, audience: "https://other.test/"));

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("isn't valid");
    }

    [Test]
    public async Task ExpiredToken_IsRefused()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);

        var response = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(Subject, issuedAt: DateTime.UtcNow.AddMinutes(-30), lifetime: TimeSpan.FromMinutes(10))
        );

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("isn't valid");
    }

    [Test]
    public async Task TokenNotValidYet_IsRefused()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);

        var response = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(Subject, issuedAt: DateTime.UtcNow.AddMinutes(10))
        );

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
    }

    [Test]
    [Arguments(30 * 60)]
    [Arguments(24 * 60 + 11)]
    public async Task TokenValidForTooLong_IsRefused(int minutes)
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);

        var response = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(Subject, lifetime: TimeSpan.FromMinutes(minutes))
        );

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("must expire within 24 hours");
    }

    [Test]
    public async Task TokenOfAzurePipelines_ValidFor24HoursAnd5Minutes_IsAccepted()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);

        var response = await RequestTokenAsync(
            "client",
            _issuer.CreateToken(Subject, lifetime: TimeSpan.FromHours(24) + TimeSpan.FromMinutes(5))
        );

        await Assert.That(response.AccessToken).IsNotNullOrEmpty();
    }

    [Test]
    public async Task TokenSignedWithAnotherKey_IsRefused()
    {
        using var other = new FakeIssuer();
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);

        // the right issuer and key ID, but not its key
        var response = await RequestTokenAsync("client", other.CreateToken(Subject, keyId: _issuer.KeyId));

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("isn't valid");
    }

    [Test]
    public async Task UnsignedToken_IsRefused()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);
        var unsigned = new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = CiIssuer,
                Audience = Audience,
                Expires = DateTime.UtcNow.AddMinutes(5),
                Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = Subject },
            }
        );

        var response = await RequestTokenAsync("client", unsigned);

        await Assert.That(response.Error).IsNotNull();
        await Assert.That(response.AccessToken).IsNull();
    }

    [Test]
    public async Task UnreachableIssuer_IsRefused()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject, issuer: DownIssuer);

        var response = await RequestTokenAsync("client", _issuer.CreateToken(Subject, issuer: DownIssuer));

        await Assert.That(response.Error).IsEqualTo(Errors.InvalidClient);
        await Assert.That(response.ErrorDescription).Contains("couldn't be reached");
    }

    [Test]
    public async Task IssuerKeyRotation_IsPickedUp()
    {
        await CreateClientAsync("client");
        await AddCredentialAsync("client", Subject);
        await Assert.That((await RequestTokenAsync("client", _issuer.CreateToken(Subject))).AccessToken).IsNotNull();

        _issuer.RotateKey();
        // the keys are fetched again for an unknown key, but not more often than every 30 seconds
        await Assert.That((await RequestTokenAsync("client", _issuer.CreateToken(Subject))).Error).IsNotNull();
        _time.Now += FederatedIssuerKeys.MinRefreshInterval;

        var response = await RequestTokenAsync("client", _issuer.CreateToken(Subject));
        await Assert.That(response.Error).IsNull();
        await Assert.That(response.AccessToken).IsNotNullOrEmpty();
    }

    private async Task<ClientKey> CreateClientAsync(string clientId)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        var key = ClientKey.Generate();
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientType = ClientTypes.Confidential,
            Permissions = { Permissions.Endpoints.Token, Permissions.GrantTypes.ClientCredentials },
        };
        ClientKeys.AddKey(descriptor, key, DateTimeOffset.UtcNow);
        await manager.CreateAsync(descriptor);
        return key;
    }

    private async Task<FederatedCredentialEntity> AddCredentialAsync(
        string clientId,
        string? subject,
        Dictionary<string, string>? conditions = null,
        string issuer = CiIssuer,
        string audience = Audience
    )
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var application = await manager.FindByClientIdAsync(clientId);
        var credential = new FederatedCredentialEntity
        {
            ApplicationId = (await manager.GetIdAsync(application!))!,
            Name = "CI",
            Provider = FederatedProvider.Generic,
            Issuer = issuer,
            Audience = audience,
            Subject = subject,
            ClaimConditions = conditions ?? [],
            Creator = "test",
            Modifier = "test",
        };
        dbContext.FederatedCredentials.Add(credential);
        await dbContext.SaveChangesAsync();
        return credential;
    }

    private async Task<OpenIddictResponse> RequestTokenAsync(string clientId, string assertion, bool refuse = false)
    {
        var parameters = new Dictionary<string, string>
        {
            [Parameters.GrantType] = GrantTypes.ClientCredentials,
            [Parameters.ClientId] = clientId,
            [Parameters.ClientAssertionType] = ClientAssertion.AssertionType,
            [Parameters.ClientAssertion] = assertion,
        };
        if (refuse)
        {
            parameters["refuse"] = "true";
        }

        using var response = await _client.PostAsync("/connect/token", new FormUrlEncodedContent(parameters));
        var json = await response.Content.ReadAsStringAsync();
        return JsonSerializer.Deserialize<OpenIddictResponse>(json)!;
    }

    /// <summary>
    /// A CI system's OIDC issuer: serves <c>{issuer}/.well-known/openid-configuration</c> and <c>{issuer}/jwks</c> for any
    /// issuer URL, and signs id tokens with its current key (ES256).
    /// </summary>
    private sealed class FakeIssuer : HttpMessageHandler
    {
        private ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        public string KeyId { get; private set; } = Guid.NewGuid().ToString("N");

        public void RotateKey()
        {
            _key.Dispose();
            _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            KeyId = Guid.NewGuid().ToString("N");
        }

        public string CreateToken(
            string subject,
            string issuer = CiIssuer,
            string audience = Audience,
            DateTime? issuedAt = null,
            TimeSpan? lifetime = null,
            string? keyId = null,
            Dictionary<string, object>? claims = null
        )
        {
            var now = issuedAt ?? DateTime.UtcNow;
            var payload = new Dictionary<string, object>(claims ?? [])
            {
                [JwtRegisteredClaimNames.Sub] = subject,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            };

            return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(
                new SecurityTokenDescriptor
                {
                    TokenType = "JWT",
                    Issuer = issuer,
                    Audience = audience,
                    IssuedAt = now,
                    NotBefore = now,
                    Expires = now.Add(lifetime ?? TimeSpan.FromMinutes(5)),
                    Claims = payload,
                    SigningCredentials = new SigningCredentials(
                        new ECDsaSecurityKey(_key) { KeyId = keyId ?? KeyId },
                        SecurityAlgorithms.EcdsaSha256
                    ),
                }
            );
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var url = request.RequestUri!.GetLeftPart(UriPartial.Path);
            object document;
            if (url.StartsWith(DownIssuer, StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
            }

            if (url.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
            {
                var issuer = url[..^"/.well-known/openid-configuration".Length];
                document = new Dictionary<string, object> { ["issuer"] = issuer, ["jwks_uri"] = $"{issuer}/jwks" };
            }
            else if (url.EndsWith("/jwks", StringComparison.Ordinal))
            {
                var parameters = _key.ExportParameters(false);
                document = new Dictionary<string, object>
                {
                    ["keys"] = new[]
                    {
                        new Dictionary<string, string>
                        {
                            ["kty"] = "EC",
                            ["crv"] = "P-256",
                            ["alg"] = "ES256",
                            ["use"] = "sig",
                            ["kid"] = KeyId,
                            ["x"] = Base64UrlEncoder.Encode(parameters.Q.X),
                            ["y"] = Base64UrlEncoder.Encode(parameters.Q.Y),
                        },
                    },
                };
            }
            else
            {
                return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
            }

            return Task.FromResult(
                new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = JsonContent.Create(document) }
            );
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _key.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
