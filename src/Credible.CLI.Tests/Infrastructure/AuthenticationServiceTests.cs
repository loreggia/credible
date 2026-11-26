using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure;
using Duende.IdentityModel.Client;
using Microsoft.Extensions.Logging.Abstractions;

namespace Credible.CLI.Tests.Infrastructure;

public class AuthenticationServiceTests
{
    private const string Authority = "https://credible.test";

    [Test]
    [Arguments("", "secret")]
    [Arguments("id", "")]
    [Arguments("", "")]
    public async Task MissingCredentials_FailWithoutContactingTheServer(string clientId, string clientSecret)
    {
        var server = new StubOpenIdServer();
        var service = CreateService(server, clientId, clientSecret);

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    public async Task ValidCredentials_ReturnAccessToken()
    {
        var server = new StubOpenIdServer();
        var service = CreateService(server, "client", "s3cret");

        var token = await service.GetAccessTokenAsync();

        await Assert.That(token).IsEqualTo("access-token");
        var tokenRequest = server.TokenRequestBody!;
        await Assert.That(tokenRequest).Contains("grant_type=client_credentials");
        await Assert.That(tokenRequest).Contains("scope=api");
        // client_secret_basic: the credentials go in the Authorization header
        await Assert
            .That(server.TokenRequestAuthorization)
            .IsEqualTo("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("client:s3cret")));
    }

    [Test]
    public async Task DiscoveryFails_IsConnectionFailed()
    {
        var server = new StubOpenIdServer { DiscoveryStatus = HttpStatusCode.ServiceUnavailable };
        var service = CreateService(server, "client", "secret");

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
    }

    [Test]
    public async Task InvalidCredentials_AreAuthenticationFailed()
    {
        var server = new StubOpenIdServer
        {
            TokenStatus = HttpStatusCode.BadRequest,
            TokenResponse =
                """{"error":"invalid_client","error_description":"The specified client credentials are invalid."}""",
        };
        var service = CreateService(server, "client", "wrong");

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
    }

    [Test]
    public async Task EmptyToken_IsAuthenticationFailed()
    {
        var server = new StubOpenIdServer { TokenResponse = """{"access_token":"","token_type":"Bearer"}""" };
        var service = CreateService(server, "client", "secret");

        var exception = await Assert.ThrowsAsync<CliException>(service.GetAccessTokenAsync);

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
    }

    private static AuthenticationService CreateService(StubOpenIdServer server, string clientId, string clientSecret)
    {
        var httpClient = new HttpClient(server) { BaseAddress = new Uri(Authority) };
        var options = Microsoft.Extensions.Options.Options.Create(
            new AuthenticationOptions { ClientId = clientId, ClientSecret = clientSecret }
        );
        return new AuthenticationService(
            options,
            new AuthenticationApiClient(httpClient),
            NullLogger<AuthenticationService>.Instance
        );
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

        public string? TokenRequestBody { get; private set; }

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
                    TokenRequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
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
