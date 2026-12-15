using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure;
using Credible.CLI.Infrastructure.Federation;
using Credible.CLI.Login;
using Credible.Shared;
using Credible.Shared.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Credible.CLI.Tests.Infrastructure;

public class AuthenticationServiceTests
{
    private const string Authority = StubOidcServer.Url;

    [Test]
    [Arguments("", true)]
    [Arguments("id", false)]
    public async Task IncompleteCredentials_FailWithoutContactingTheServer(string clientId, bool withKey)
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer();
        var service = CreateService(server, clientId, withKey ? key.ExportPrivateKeyPem() : "");

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    public async Task ValidCredentials_SendAnAssertion_AndReturnTheAccessToken()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer();
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var token = await service.GetAccessTokenAsync();

        await Assert.That(token.Value).IsEqualTo("access-token");
        var form = server.TokenForms.Last();
        await Assert.That(form["grant_type"]).IsEqualTo("client_credentials");
        await Assert.That(form["scope"]).IsEqualTo("api");
        await Assert.That(form["client_id"]).IsEqualTo("client");
        await Assert.That(form["client_assertion_type"]).IsEqualTo(ClientAssertion.AssertionType);
        await Assert.That(form.ContainsKey("client_secret")).IsFalse();
        await Assert.That(server.TokenAuthorization).IsNull();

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
            var server = new StubOidcServer();

            var token = await CreateService(server, "client", path).GetAccessTokenAsync();

            await Assert.That(token.Value).IsEqualTo("access-token");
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
        var server = new StubOidcServer();

        await CreateService(server, "client", rsa.ExportPkcs8PrivateKeyPem()).GetAccessTokenAsync();

        var assertion = new JsonWebToken(server.TokenForms.Last()["client_assertion"]);
        await Assert.That(assertion.Alg).IsEqualTo("RS256");
    }

    [Test]
    [Arguments("no-such-file.pem")]
    [Arguments("-----BEGIN PRIVATE KEY-----\nAAAA\n-----END PRIVATE KEY-----")]
    public async Task InvalidKey_IsInvalidArgument(string clientKey)
    {
        var server = new StubOidcServer();

        var exception = await Assert.ThrowsAsync<CliException>(() =>
            CreateService(server, "client", clientKey).GetAccessTokenAsync()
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
        var server = new StubOidcServer();
        var service = CreateService(server, "client", value, loggerFactory: loggerFactory);

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(logs.Errors).IsNotEmpty();
        await Assert.That(string.Join("\n", logs.Errors)).DoesNotContain(value[..20]);
    }

    [Test]
    public async Task PublicKey_IsInvalidArgument()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer();

        var exception = await Assert.ThrowsAsync<CliException>(() =>
            CreateService(server, "client", key.ExportPublicKeyPem()).GetAccessTokenAsync()
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task DiscoveryFails_IsConnectionFailed()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer { DiscoveryStatus = HttpStatusCode.ServiceUnavailable };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
        await Assert.That(exception.Message).Contains("Could not connect to the authentication endpoint");
    }

    [Test]
    public async Task InvalidCredentials_AreAuthenticationFailed()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer
        {
            TokenStatus = HttpStatusCode.BadRequest,
            TokenResponse =
                """{"error":"invalid_client","error_description":"The specified client credentials are invalid."}""",
        };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
    }

    [Test]
    public async Task EmptyToken_IsAuthenticationFailed()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer { TokenResponse = """{"access_token":"","token_type":"Bearer"}""" };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
    }

    [Test]
    public async Task Token_IsReused_UntilShortlyBeforeItExpires()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer();
        var time = new FakeTimeProvider();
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
        var server = new StubOidcServer();
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        var tokens = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => service.GetAccessTokenAsync()));

        await Assert.That(tokens.Select(t => t.Value).Distinct().Single()).IsEqualTo("access-token");
        await Assert.That(server.Requests.Count(r => r == "/connect/token")).IsEqualTo(1);
    }

    [Test]
    public async Task FailedRequest_IsNotCached()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer { TokenStatus = HttpStatusCode.BadRequest };
        var service = CreateService(server, "client", key.ExportPrivateKeyPem());

        await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());
        await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(server.Requests.Count(r => r == "/connect/token")).IsEqualTo(2);
    }

    [Test]
    public async Task NoClientAndNoLogin_FailsWithoutContactingTheServer()
    {
        var server = new StubOidcServer();
        var service = CreateService(server, "", "");

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains("credible login");
        await Assert.That(exception.Message).Contains("Credible__Authentication__ClientId");
        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    public async Task Login_WithAValidAccessToken_IsUsedWithoutContactingTheServer()
    {
        var server = new StubOidcServer();
        var time = new FakeTimeProvider();
        var credentials = new FakeCredentialStore();
        await credentials.SetAsync(Authority, Login(time, TimeSpan.FromMinutes(10)), CancellationToken.None);
        var service = CreateService(server, "", "", time, credentials);

        var token = await service.GetAccessTokenAsync();

        await Assert.That(service.GetMethod()).IsEqualTo(AuthenticationMethod.UserLogin);
        await Assert.That(token.Value).IsEqualTo("stored-access-token");
        await Assert.That(server.Requests).IsEmpty();
    }

    [Test]
    public async Task Login_WithAnExpiredAccessToken_IsRefreshed_AndTheNewTokensAreStored()
    {
        var server = new StubOidcServer
        {
            TokenResponse =
                """{"access_token":"new-access-token","refresh_token":"new-refresh-token","token_type":"Bearer","expires_in":3600}""",
        };
        var time = new FakeTimeProvider();
        var credentials = new FakeCredentialStore();
        // within the margin: replaced rather than used on the way to expiring
        await credentials.SetAsync(Authority + "/", Login(time, TimeSpan.FromSeconds(20)), CancellationToken.None);
        var service = CreateService(server, "", "", time, credentials);

        var token = await service.GetAccessTokenAsync();

        await Assert.That(token.Value).IsEqualTo("new-access-token");
        var form = server.TokenForms.Last();
        await Assert.That(form["grant_type"]).IsEqualTo("refresh_token");
        await Assert.That(form["refresh_token"]).IsEqualTo("stored-refresh-token");
        await Assert.That(form["client_id"]).IsEqualTo(SharedGlobals.CliClientId);
        await Assert.That(form.ContainsKey("client_assertion")).IsFalse();

        var stored = credentials.Get(Authority)!;
        await Assert.That(stored.RefreshToken).IsEqualTo("new-refresh-token");
        await Assert.That(stored.AccessToken).IsEqualTo("new-access-token");
        await Assert.That(stored.AccessTokenExpiresAt).IsEqualTo(time.GetUtcNow().AddHours(1));
    }

    [Test]
    public async Task Login_RefreshedByAnotherCommandMeanwhile_IsUsedWithoutAnotherRefresh()
    {
        var server = new StubOidcServer();
        var time = new FakeTimeProvider();
        var credentials = new FakeCredentialStore();
        await credentials.SetAsync(Authority, Login(time, TimeSpan.Zero), CancellationToken.None);
        credentials.BeforeUpdate = () =>
            credentials.Logins[CredentialStore.GetKey(Authority)] = new StoredLogin
            {
                RefreshToken = "refreshed-refresh-token",
                AccessToken = "refreshed-access-token",
                AccessTokenExpiresAt = time.GetUtcNow().AddHours(1),
            };
        var writes = credentials.Writes;
        var service = CreateService(server, "", "", time, credentials);

        var token = await service.GetAccessTokenAsync();

        await Assert.That(token.Value).IsEqualTo("refreshed-access-token");
        await Assert.That(server.Requests).IsEmpty();
        await Assert.That(credentials.Writes).IsEqualTo(writes);
    }

    [Test]
    public async Task Login_RefreshedByTwoProcessesAtOnce_IsRefreshedOnce()
    {
        // the server replaces the refresh token on each use: a second use of the old one would revoke the login
        var server = new StubOidcServer
        {
            TokenResponse =
                """{"access_token":"new-access-token","refresh_token":"new-refresh-token","token_type":"Bearer","expires_in":3600}""",
        };
        var directory = Directory.CreateTempSubdirectory("credible-refresh-tests").FullName;
        try
        {
            var environment = new CliTestHost.FakeEnvironment(directory);
            environment.Variables[ConfigDirectory.Variable] = directory;
            var time = new FakeTimeProvider();
            await new CredentialStore(environment).SetAsync(
                Authority,
                Login(time, TimeSpan.Zero),
                CancellationToken.None
            );

            // a store each, as in two processes
            var tokens = await Task.WhenAll(
                Enumerable
                    .Range(0, 4)
                    .Select(_ =>
                        Task.Run(() =>
                            CreateService(server, "", "", time, new CredentialStore(environment)).GetAccessTokenAsync()
                        )
                    )
            );

            await Assert.That(tokens.Select(t => t.Value).Distinct()).IsEquivalentTo(["new-access-token"]);
            await Assert.That(server.Requests.Count(r => r == "/connect/token")).IsEqualTo(1);
            await Assert
                .That(new CredentialStore(environment).Get(Authority)!.RefreshToken)
                .IsEqualTo("new-refresh-token");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task WaitForTheLogins_IsCancelledWithTheCommand()
    {
        var directory = Directory.CreateTempSubdirectory("credible-cancel-tests").FullName;
        try
        {
            var environment = new CliTestHost.FakeEnvironment(directory);
            environment.Variables[ConfigDirectory.Variable] = directory;
            var credentials = new CredentialStore(environment);
            var time = new FakeTimeProvider();
            await credentials.SetAsync(Authority, Login(time, TimeSpan.Zero), CancellationToken.None);
            var server = new StubOidcServer();
            var service = CreateService(server, "", "", time, credentials);

            // another command is refreshing the login
            await using (
                await FileLock.AcquireAsync(Path.Combine(directory, StoredCredentials.FileName), CancellationToken.None)
            )
            {
                using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
                await Assert.ThrowsAsync<OperationCanceledException>(() =>
                    service.GetAccessTokenAsync(cancellation.Token)
                );
            }

            await Assert.That(server.Requests).IsEmpty();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public async Task Refresh_AsTheCommandIsCancelled_StoresTheNewTokens()
    {
        // the server has replaced the refresh token: the old one would revoke the login if it was used again
        using var cancellation = new CancellationTokenSource();
        var server = new StubOidcServer
        {
            RefreshToken = "new-refresh-token",
            OnAnswered = path =>
            {
                if (path == "/connect/token")
                {
                    cancellation.Cancel();
                }
            },
        };
        var time = new FakeTimeProvider();
        var credentials = new FakeCredentialStore();
        await credentials.SetAsync(Authority, Login(time, TimeSpan.Zero), CancellationToken.None);
        var service = CreateService(server, "", "", time, credentials);

        var token = await service.GetAccessTokenAsync(cancellation.Token);

        await Assert.That(token.Value).IsEqualTo("access-token");
        await Assert.That(credentials.Get(Authority)!.RefreshToken).IsEqualTo("new-refresh-token");
    }

    [Test]
    public async Task Refresh_EndsBeforeOtherCommandsStopWaitingForTheLogins()
    {
        // the refresh is made while the logins are locked
        await Assert.That(UserTokenSource.RequestTimeout).IsLessThan(FileLock.Timeout);
    }

    [Test]
    public async Task Login_ThatWasRevoked_IsAuthenticationFailed_AndRemoved()
    {
        var server = new StubOidcServer
        {
            TokenStatus = HttpStatusCode.BadRequest,
            TokenResponse = """{"error":"invalid_grant","error_description":"The token is no longer valid."}""",
        };
        var time = new FakeTimeProvider();
        var credentials = new FakeCredentialStore();
        await credentials.SetAsync(Authority, Login(time, TimeSpan.FromMinutes(-1)), CancellationToken.None);
        var service = CreateService(server, "", "", time, credentials);

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert.That(exception.Message).Contains("credible login");
        await Assert.That(credentials.Logins).IsEmpty();
    }

    [Test]
    public async Task ClientCredentials_WinOverALogin()
    {
        using var key = ClientKey.Generate();
        var server = new StubOidcServer();
        var time = new FakeTimeProvider();
        var credentials = new FakeCredentialStore();
        await credentials.SetAsync(Authority, Login(time, TimeSpan.FromMinutes(10)), CancellationToken.None);
        var service = CreateService(server, "client", key.ExportPrivateKeyPem(), time, credentials);

        var token = await service.GetAccessTokenAsync();

        await Assert.That(service.GetMethod()).IsEqualTo(AuthenticationMethod.ClientCredentials);
        await Assert.That(token.Value).IsEqualTo("access-token");
        await Assert.That(server.TokenForms.Last()["grant_type"]).IsEqualTo("client_credentials");
    }

    [Test]
    public async Task Login_OfAnotherServer_IsNotUsed()
    {
        var server = new StubOidcServer();
        var time = new FakeTimeProvider();
        var credentials = new FakeCredentialStore();
        await credentials.SetAsync("https://other.test", Login(time, TimeSpan.FromMinutes(10)), CancellationToken.None);
        var service = CreateService(server, "", "", time, credentials);

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    private static StoredLogin Login(TimeProvider time, TimeSpan accessTokenValidFor) =>
        new()
        {
            RefreshToken = "stored-refresh-token",
            AccessToken = "stored-access-token",
            AccessTokenExpiresAt = time.GetUtcNow() + accessTokenValidFor,
        };

    private static AuthenticationService CreateService(
        StubOidcServer server,
        string clientId,
        string clientKey,
        TimeProvider? timeProvider = null,
        ICredentialStore? credentials = null,
        ILoggerFactory? loggerFactory = null
    )
    {
        var httpClient = new HttpClient(server) { BaseAddress = new Uri(Authority) };
        var apiClient = new AuthenticationApiClient(httpClient);
        var options = Microsoft.Extensions.Options.Options.Create(
            new AuthenticationOptions { ClientId = clientId, ClientKey = clientKey }
        );
        var serverOptions = Microsoft.Extensions.Options.Options.Create(new ServerOptions { Url = Authority });
        loggerFactory ??= NullLoggerFactory.Instance;
        timeProvider ??= TimeProvider.System;
        credentials ??= new FakeCredentialStore();
        return new AuthenticationService(
            options,
            serverOptions,
            credentials,
            new ClientCredentialsTokenSource(
                options,
                apiClient,
                loggerFactory.CreateLogger<ClientCredentialsTokenSource>(),
                timeProvider
            ),
            new FederatedTokenSource(options, [], apiClient, timeProvider),
            new UserTokenSource(
                serverOptions,
                credentials,
                apiClient,
                loggerFactory.CreateLogger<UserTokenSource>(),
                timeProvider
            ),
            timeProvider
        );
    }
}
