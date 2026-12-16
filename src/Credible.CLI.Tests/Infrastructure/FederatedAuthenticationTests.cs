using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure;
using Credible.CLI.Infrastructure.Federation;
using Credible.CLI.Login;
using Credible.Shared.Authentication;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Credible.CLI.Tests.Infrastructure;

/// <summary>
/// <c>--federated</c>: the CI job's id token as the client assertion, fetched from GitHub Actions, GitLab or Azure
/// Pipelines (<see cref="CiStub"/>), and where it ranks among the ways to authenticate.
/// </summary>
public class FederatedAuthenticationTests
{
    private const string Authority = StubOidcServer.Url;
    private const string GitHubUrl = "https://pipelines.github.test/token?api-version=2.0";
    private const string AzureUrl = "https://dev.azure.test/org/_apis/oidctoken";

    private readonly StubOidcServer _server = new();
    private readonly CiStub _ci = new();
    private readonly CliTestHost.FakeEnvironment _environment = new(Directory.GetCurrentDirectory());
    private readonly FakeCredentialStore _credentials = new();

    [Test]
    public async Task GitHub_RequestsTheTokenForTheServersIssuer_AndSendsItAsTheAssertion()
    {
        UseGitHub();
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "github" });

        var token = await service.GetAccessTokenAsync();

        await Assert.That(service.GetMethod()).IsEqualTo(AuthenticationMethod.Federated);
        await Assert.That(token.Value).IsEqualTo("access-token");

        var ciRequest = _ci.Requests.Single();
        await Assert.That(ciRequest.Method).IsEqualTo(HttpMethod.Get);
        await Assert.That(ciRequest.Url).IsEqualTo($"{GitHubUrl}&audience={Uri.EscapeDataString(Authority + "/")}");
        await Assert.That(ciRequest.Authorization).IsEqualTo("Bearer gh-request-token");

        var form = _server.TokenForms.Single();
        await Assert.That(form["grant_type"]).IsEqualTo("client_credentials");
        await Assert.That(form["client_id"]).IsEqualTo("client");
        await Assert.That(form["client_assertion_type"]).IsEqualTo(ClientAssertion.AssertionType);
        await Assert.That(form["client_assertion"]).IsEqualTo("github-id-token");
        await Assert.That(form["scope"]).IsEqualTo("api");
    }

    [Test]
    public async Task GitHub_WithAnAudience_RequestsTheTokenForIt()
    {
        UseGitHub();
        var service = CreateService(
            new AuthenticationOptions
            {
                ClientId = "client",
                Federated = "github",
                FederatedAudience = "credible-ci",
            }
        );

        await service.GetAccessTokenAsync();

        await Assert.That(_ci.Requests.Single().Url).EndsWith("&audience=credible-ci");
    }

    [Test]
    public async Task GitHub_WithoutIdTokenPermission_IsInvalidArgument()
    {
        _environment.Variables["GITHUB_ACTIONS"] = "true";
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "github" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains("id-token: write");
        await Assert.That(_server.TokenForms).IsEmpty();
    }

    [Test]
    public async Task GitHub_RefusingTheRequest_IsAuthenticationFailed()
    {
        UseGitHub();
        _ci.Status = HttpStatusCode.Forbidden;
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "github" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert.That(exception.Message).Contains("403");
    }

    [Test]
    public async Task GitLab_SendsTheTokenOfTheVariable()
    {
        _environment.Variables[AuthenticationOptions.DefaultFederatedTokenVariable] = " gitlab-id-token\n";
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "gitlab" });

        await service.GetAccessTokenAsync();

        await Assert.That(_server.TokenForms.Single()["client_assertion"]).IsEqualTo("gitlab-id-token");
        await Assert.That(_ci.Requests).IsEmpty();
    }

    [Test]
    public async Task GitLab_WithAnotherVariable_SendsItsToken()
    {
        _environment.Variables["MY_TOKEN"] = "gitlab-id-token";
        var service = CreateService(
            new AuthenticationOptions
            {
                ClientId = "client",
                Federated = "gitlab",
                FederatedTokenVariable = "MY_TOKEN",
            }
        );

        await service.GetAccessTokenAsync();

        await Assert.That(_server.TokenForms.Single()["client_assertion"]).IsEqualTo("gitlab-id-token");
    }

    [Test]
    public async Task GitLab_WithoutTheVariable_IsInvalidArgument()
    {
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "gitlab" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains("id_tokens");
        await Assert.That(exception.Message).Contains(AuthenticationOptions.DefaultFederatedTokenVariable);
    }

    [Test]
    public async Task Bitbucket_SendsTheStepsToken()
    {
        _environment.Variables[BitbucketTokenProvider.TokenVariable] = " bitbucket-id-token\n";
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "bitbucket" });

        await service.GetAccessTokenAsync();

        await Assert.That(_server.TokenForms.Single()["client_assertion"]).IsEqualTo("bitbucket-id-token");
        await Assert.That(_ci.Requests).IsEmpty();
    }

    [Test]
    public async Task Bitbucket_WithoutTheToken_IsInvalidArgument()
    {
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "bitbucket" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains(BitbucketTokenProvider.TokenVariable);
        await Assert.That(exception.Message).Contains("oidc");
    }

    [Test]
    public async Task TeamCity_SendsTheBuildsToken()
    {
        _environment.Variables[TeamCityTokenProvider.TokenVariable] = " teamcity-id-token\n";
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "teamcity" });

        await service.GetAccessTokenAsync();

        await Assert.That(_server.TokenForms.Single()["client_assertion"]).IsEqualTo("teamcity-id-token");
        await Assert.That(_ci.Requests).IsEmpty();
    }

    [Test]
    public async Task TeamCity_WithoutTheToken_IsInvalidArgument()
    {
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "teamcity" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains(TeamCityTokenProvider.TokenVariable);
        await Assert.That(exception.Message).Contains("OIDC Token (in build parameters)");
    }

    [Test]
    public async Task Azure_RequestsTheTokenForTheServiceConnection()
    {
        UseAzure();
        var service = CreateService(
            new AuthenticationOptions
            {
                ClientId = "client",
                Federated = "azure",
                FederatedServiceConnection = "connection-id",
            }
        );

        await service.GetAccessTokenAsync();

        var ciRequest = _ci.Requests.Single();
        await Assert.That(ciRequest.Method).IsEqualTo(HttpMethod.Post);
        await Assert
            .That(ciRequest.Url)
            .IsEqualTo($"{AzureUrl}?api-version=7.1-preview.1&serviceConnectionId=connection-id");
        await Assert.That(ciRequest.Authorization).IsEqualTo("Bearer system-access-token");
        await Assert.That(_server.TokenForms.Single()["client_assertion"]).IsEqualTo("azure-id-token");
    }

    [Test]
    public async Task Azure_RefusingTheRequest_ShowsAzuresReason()
    {
        UseAzure();
        _ci.Status = HttpStatusCode.BadRequest;
        _ci.Body =
            """{"count":123,"value":"There is no explicit reference to service connection connection-id from current stage Job.__default."}""";
        var service = CreateService(
            new AuthenticationOptions
            {
                ClientId = "client",
                Federated = "azure",
                FederatedServiceConnection = "connection-id",
            }
        );

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert
            .That(exception.Message)
            .IsEqualTo(
                "Azure Pipelines refused the id token request (400 Bad Request): There is no explicit reference to "
                    + "service connection connection-id from current stage Job.__default."
            );
    }

    [Test]
    public async Task Azure_WithoutTheServiceConnection_IsInvalidArgument()
    {
        UseAzure();
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "azure" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains(Globals.GlobalOptions.FederatedServiceConnection);
    }

    [Test]
    public async Task Azure_WithoutTheAccessToken_IsInvalidArgument()
    {
        UseAzure();
        _environment.Variables.Remove(AzureDevOpsTokenProvider.AccessTokenVariable);
        var service = CreateService(
            new AuthenticationOptions
            {
                ClientId = "client",
                Federated = "azure",
                FederatedServiceConnection = "connection-id",
            }
        );

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains("System.AccessToken");
    }

    [Test]
    [Arguments("GITHUB_ACTIONS", "github-id-token")]
    [Arguments("TF_BUILD", "azure-id-token")]
    [Arguments("GITLAB_CI", "gitlab-id-token")]
    [Arguments("BITBUCKET_BUILD_NUMBER", "bitbucket-id-token")]
    [Arguments("TEAMCITY_VERSION", "teamcity-id-token")]
    public async Task Auto_DetectsTheCiSystem(string variable, string expectedToken)
    {
        UseGitHub();
        UseAzure();
        _environment.Variables.Remove("GITHUB_ACTIONS");
        _environment.Variables.Remove("TF_BUILD");
        _environment.Variables[variable] = "True";
        _environment.Variables[AuthenticationOptions.DefaultFederatedTokenVariable] = "gitlab-id-token";
        _environment.Variables[BitbucketTokenProvider.TokenVariable] = "bitbucket-id-token";
        _environment.Variables[TeamCityTokenProvider.TokenVariable] = "teamcity-id-token";
        var service = CreateService(
            new AuthenticationOptions
            {
                ClientId = "client",
                Federated = "auto",
                FederatedServiceConnection = "connection-id",
            }
        );

        await service.GetAccessTokenAsync();

        await Assert.That(_server.TokenForms.Single()["client_assertion"]).IsEqualTo(expectedToken);
    }

    [Test]
    public async Task Auto_OutsideACiSystem_UsesTheLogin()
    {
        var time = new FakeTimeProvider();
        await _credentials.SetAsync(
            Authority,
            new StoredLogin
            {
                RefreshToken = "refresh",
                AccessToken = "stored-access-token",
                AccessTokenExpiresAt = time.GetUtcNow().AddMinutes(10),
            },
            CancellationToken.None
        );
        var service = CreateService(new AuthenticationOptions { Federated = "auto" }, time);

        var token = await service.GetAccessTokenAsync();

        await Assert.That(service.GetMethod()).IsEqualTo(AuthenticationMethod.UserLogin);
        await Assert.That(token.Value).IsEqualTo("stored-access-token");
    }

    [Test]
    public async Task Auto_OutsideACiSystem_WithAClientId_IsIncompleteClientCredentials()
    {
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "auto" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(service.GetMethod()).IsEqualTo(AuthenticationMethod.ClientCredentials);
        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_server.Requests).IsEmpty();
    }

    [Test]
    public async Task ClientKey_WinsOverFederated()
    {
        UseGitHub();
        using var key = ClientKey.Generate();
        var service = CreateService(
            new AuthenticationOptions
            {
                ClientId = "client",
                ClientKey = key.ExportPrivateKeyPem(),
                Federated = "github",
            }
        );

        await service.GetAccessTokenAsync();

        await Assert.That(service.GetMethod()).IsEqualTo(AuthenticationMethod.ClientCredentials);
        await Assert.That(_ci.Requests).IsEmpty();
        await Assert.That(_server.TokenForms.Single()["client_assertion"]).IsNotEqualTo("github-id-token");
    }

    [Test]
    public async Task Federated_WithoutAClientId_IsInvalidArgument()
    {
        UseGitHub();
        var service = CreateService(new AuthenticationOptions { Federated = "github" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains(Globals.GlobalOptions.ClientId);
        await Assert.That(_ci.Requests).IsEmpty();
    }

    [Test]
    public async Task UnknownCiSystem_IsInvalidArgument()
    {
        var service = CreateService(new AuthenticationOptions { ClientId = "client", Federated = "jenkins" });

        var exception = await Assert.ThrowsAsync<CliException>(() => service.GetAccessTokenAsync());

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(exception.Message).Contains("github, gitlab, azure, bitbucket, teamcity, auto");
    }

    private void UseGitHub()
    {
        _environment.Variables["GITHUB_ACTIONS"] = "true";
        _environment.Variables[GitHubTokenProvider.RequestUrlVariable] = GitHubUrl;
        _environment.Variables[GitHubTokenProvider.RequestTokenVariable] = "gh-request-token";
    }

    private void UseAzure()
    {
        _environment.Variables["TF_BUILD"] = "True";
        _environment.Variables[AzureDevOpsTokenProvider.RequestUriVariable] = AzureUrl;
        _environment.Variables[AzureDevOpsTokenProvider.AccessTokenVariable] = "system-access-token";
    }

    private AuthenticationService CreateService(AuthenticationOptions authenticationOptions, TimeProvider? time = null)
    {
        time ??= TimeProvider.System;
        var apiClient = new AuthenticationApiClient(new HttpClient(_server) { BaseAddress = new Uri(Authority) });
        var options = Microsoft.Extensions.Options.Options.Create(authenticationOptions);
        var serverOptions = Microsoft.Extensions.Options.Options.Create(new ServerOptions { Url = Authority });
        var httpClientFactory = new CiStub.Factory(_ci);
        ICiTokenProvider[] providers =
        [
            new GitHubTokenProvider(_environment, httpClientFactory),
            new GitLabTokenProvider(_environment, options),
            new AzureDevOpsTokenProvider(_environment, httpClientFactory, options),
            new BitbucketTokenProvider(_environment),
            new TeamCityTokenProvider(_environment),
        ];

        return new AuthenticationService(
            options,
            serverOptions,
            _credentials,
            new ClientCredentialsTokenSource(
                options,
                apiClient,
                NullLogger<ClientCredentialsTokenSource>.Instance,
                time
            ),
            new FederatedTokenSource(options, providers, apiClient, time),
            new UserTokenSource(serverOptions, _credentials, apiClient, NullLogger<UserTokenSource>.Instance, time),
            time
        );
    }

    /// <summary>
    /// The id token endpoints of GitHub Actions (<c>{"value"}</c>) and Azure Pipelines (<c>{"oidcToken"}</c>).
    /// </summary>
    private sealed class CiStub : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        /// <summary>
        /// The response's body instead of the token's.
        /// </summary>
        public string? Body { get; set; }

        public List<(HttpMethod Method, string Url, string? Authorization)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var url = request.RequestUri!.ToString();
            Requests.Add((request.Method, url, request.Headers.Authorization?.ToString()));

            var body = Body
                ?? (
                    url.StartsWith(AzureUrl, StringComparison.Ordinal)
                        ? """{"oidcToken":"azure-id-token"}"""
                        : """{"count":1,"value":"github-id-token"}"""
                );
            return Task.FromResult(
                new HttpResponseMessage(Status) { Content = new StringContent(body, Encoding.UTF8, "application/json") }
            );
        }

        public sealed class Factory(CiStub stub) : IHttpClientFactory
        {
            public HttpClient CreateClient(string name) => new(stub, disposeHandler: false);
        }
    }
}
