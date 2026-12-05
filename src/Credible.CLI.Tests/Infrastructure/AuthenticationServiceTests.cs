using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure;
using Credible.Shared.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Credible.CLI.Tests.Infrastructure;

public class AuthenticationServiceTests
{
    private const string Authority = "https://credible.test";

    [Test]
    [Arguments("", true)]
    [Arguments("id", false)]
    [Arguments("", false)]
    public async Task MissingCredentials_FailWithoutContactingTheServer(string clientId, bool withKey)
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer();
        var service = CreateService(server, clientId, withKey ? key.ExportPrivateKeyPem() : "");

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    public async Task ValidCredentials_SendAnAssertion_AndReturnTheAccessToken()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer();
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var token = await service.GetAccessTokenAsync();

        await Assert.That(token).IsEqualTo("access-token");
        var form = server.TokenRequestForm!;
        await Assert.That(form["grant_type"]).IsEqualTo("client_credentials");
        await Assert.That(form["scope"]).IsEqualTo("api");
        await Assert.That(form["client_id"]).IsEqualTo("client");
        await Assert.That(form["client_assertion_type"]).IsEqualTo(ClientAssertion.AssertionType);
        await Assert.That(form.ContainsKey("client_secret")).IsFalse();
        await Assert.That(server.TokenRequestAuthorization).IsNull();

        // signed with the client's key, for the issuer from the discovery document
        using var publicKey = ClientKey.ImportPem(key.ExportPublicKeyPem());
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(
            form["client_assertion"],
            new TokenValidationParameters
            {
                ValidIssuer = "client",
                ValidAudience = Authority + "/",
                ValidTypes = [ClientAssertion.TokenType],
                IssuerSigningKey = publicKey.SecurityKey,
            }
        );
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task KeyFile_IsRead()
    {
        using var key = ClientKey.Generate();
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, key.ExportPrivateKeyPem());
            var server = new StubOpenIdServer();

            var token = await CreateService(server, "client", path).GetAccessTokenAsync();

            await Assert.That(token).IsEqualTo("access-token");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task RsaKey_SignsWithRs256()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var server = new StubOpenIdServer();

        await CreateService(server, "client", rsa.ExportPkcs8PrivateKeyPem()).GetAccessTokenAsync();

        var assertion = new JsonWebToken(server.TokenRequestForm!["client_assertion"]);
        await Assert.That(assertion.Alg).IsEqualTo("RS256");
    }

    [Test]
    [Arguments("no-such-file.pem")]
    [Arguments("-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----")]
    public async Task InvalidKey_IsInvalidArgument(string clientKey)
    {
        var server = new StubOpenIdServer();

        var exception = await Assert.ThrowsAsync<CliException>(
            CreateService(server, "client", clientKey).GetAccessTokenAsync
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    public async Task KeyThatIsNeitherPemNorAFile_IsNotLogged()
    {
        // e.g. a base64-encoded PEM: the private key itself, so it must not end up in the pipeline's log
        using var key = ClientKey.Generate();
        var value = Convert.ToBase64String(Encoding.ASCII.GetBytes(key.ExportPrivateKeyPem()));
        var logs = new CliTestHost.LogCollector();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(logs));
        var server = new StubOpenIdServer();
        var service = new AuthenticationService(
            Microsoft.Extensions.Options.Options.Create(
                new AuthenticationOptions { ClientId = "client", ClientKey = value }
            ),
            new AuthenticationApiClient(new HttpClient(server) { BaseAddress = new Uri(Authority) }),
            loggerFactory.CreateLogger<AuthenticationService>(),
            TimeProvider.System
        );

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(logs.Errors).IsNotEmpty();
        await Assert.That(string.Join("\n", logs.Errors)).DoesNotContain(value[..20]);
    }

    [Test]
    public async Task PublicKey_IsInvalidArgument()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer();

        var exception = await Assert.ThrowsAsync<CliException>(
            CreateService(server, "client", key.ExportPublicKeyPem()).GetAccessTokenAsync
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task DiscoveryFails_IsConnectionFailed()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer { DiscoveryStatus = HttpStatusCode.ServiceUnavailable };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
    }

    [Test]
    public async Task InvalidCredentials_AreAuthenticationFailed()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer
        {
            TokenStatus = HttpStatusCode.BadRequest,
            TokenResponse =
                """{"error":"invalid_client","error_description":"The specified client credentials are invalid."}""",
        };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
    }

    [Test]
    public async Task EmptyToken_IsAuthenticationFailed()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer { TokenResponse = """{"access_token":"","token_type":"Bearer"}""" };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
    }

    [Test]
    public async Task Token_IsReused_UntilShortlyBeforeItExpires()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer();
        var time = new ManualTimeProvider();
        var service = CreateService(server, "client", key.ExportPrivateKeyPem(), time);

        await service.GetAccessTokenAsync();
        time.Advance(TimeSpan.FromMinutes(59));
        await service.GetAccessTokenAsync();
        await Assert.That(server.Requests.Count(r => r == "/connect/token")).IsEqualTo(1);

        // expires_in is an hour: replaced 30 seconds before
        time.Advance(TimeSpan.FromSeconds(31));
        await service.GetAccessTokenAsync();
        await Assert.That(server.Requests.Count(r => r == "/connect/token")).IsEqualTo(2);
    }

    [Test]
    public async Task ConcurrentCalls_RequestOneToken()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer();
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var tokens = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.GetAccessTokenAsync()));

        await Assert.That(tokens.Distinct().Single()).IsEqualTo("access-token");
        await Assert.That(server.Requests.Count(r => r == "/connect/token")).IsEqualTo(1);
    }

    [Test]
    public async Task FailedRequest_IsNotCached()
    {
        using var key = ClientKey.Generate();
        var server = new StubOpenIdServer { TokenStatus = HttpStatusCode.BadRequest };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);
        await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(server.Requests.Count(r => r == "/connect/token")).IsEqualTo(2);
    }

    private static AuthenticationService CreateService(
        StubOpenIdServer server,
        string clientId,
        string clientKey,
        TimeProvider? timeProvider = null
    )
    {
        var httpClient = new HttpClient(server) { BaseAddress = new Uri(Authority) };
        var options = Microsoft.Extensions.Options.Options.Create(
            new AuthenticationOptions { ClientId = clientId, ClientKey = clientKey }
        );
        return new AuthenticationService(
            options,
            new AuthenticationApiClient(httpClient),
            NullLogger<AuthenticationService>.Instance,
            timeProvider ?? TimeProvider.System
        );
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    /// <summary>
    /// Answers the discovery, key set and token requests of the client credentials flow.
    /// </summary>
    private sealed class StubOpenIdServer : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        public HttpStatusCode DiscoveryStatus { get; init; } = HttpStatusCode.OK;

        public HttpStatusCode TokenStatus { get; init; } = HttpStatusCode.OK;

        public string TokenResponse { get; init; } =
            """{"access_token":"access-token","token_type":"Bearer","expires_in":3600}""";

        public Dictionary<string, string>? TokenRequestForm { get; private set; }

        public string? TokenRequestAuthorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add(path);

            switch (path)
            {
                case "/.well-known/openid-configuration":
                    return Json(
                        DiscoveryStatus,
                        $$"""
                        {
                          "issuer": "{{Authority}}/",
                          "token_endpoint": "{{Authority}}/connect/token",
                          "jwks_uri": "{{Authority}}/.well-known/jwks"
                        }
                        """
                    );
                case "/.well-known/jwks":
                    return Json(HttpStatusCode.OK, """{"keys":[]}""");
                case "/connect/token":
                    var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                    TokenRequestForm = body.Split('&')
                        .Select(p => p.Split('=', 2))
                        .ToDictionary(
                            p => Uri.UnescapeDataString(p[0]),
                            p => Uri.UnescapeDataString(p[1].Replace('+', ' '))
                        );
                    TokenRequestAuthorization = request.Headers.Authorization?.ToString();
                    return Json(TokenStatus, TokenResponse);
                default:
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
