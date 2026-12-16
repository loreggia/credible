using System.Net.Http.Headers;
using System.Text.Json;
using Credible.CLI.Configuration;

namespace Credible.CLI.Infrastructure.Federation;

/// <summary>
/// Gets the OIDC id token a CI system issues for the running job, which authenticates the client instead of a key.
/// </summary>
public interface ICiTokenProvider
{
    /// <summary>
    /// The provider's name, the value of <c>--federated</c>.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Whether the CLI runs in this CI system (for <c>--federated auto</c>).
    /// </summary>
    bool IsDetected();

    /// <summary>
    /// Gets the job's id token.
    /// </summary>
    /// <param name="audience">The audience to request it for, where the CI system lets the job choose.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="CliException">The job has no id token, or it couldn't be fetched.</exception>
    Task<string> GetTokenAsync(string audience, CancellationToken cancellationToken);
}

/// <summary>
/// The names of the providers and what they share.
/// </summary>
public static class CiTokenProviders
{
    public const string GitHub = "github";
    public const string GitLab = "gitlab";
    public const string AzureDevOps = "azure";
    public const string Bitbucket = "bitbucket";
    public const string TeamCity = "teamcity";
    public const string Auto = "auto";

    /// <summary>
    /// The name of the <see cref="HttpClient"/> that requests the id tokens.
    /// </summary>
    public const string HttpClientName = "Federation";

    /// <summary>
    /// The values <c>--federated</c> accepts.
    /// </summary>
    public static readonly string[] Names = [GitHub, GitLab, AzureDevOps, Bitbucket, TeamCity, Auto];

    /// <summary>
    /// The reason in a refused request's response, e.g. Azure DevOps's <c>{"value":"There is no explicit reference to
    /// service connection …"}</c> or GitHub's <c>{"message":"…"}</c>, shortened; null without one.
    /// </summary>
    /// <param name="response">The response.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string text;
        try
        {
            text = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim();
        }
        catch (HttpRequestException)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in (string[])["message", "value", "error_description", "error"])
                {
                    if (
                        document.RootElement.TryGetProperty(name, out var value)
                        && value.ValueKind == JsonValueKind.String
                        && value.GetString() is { Length: > 0 } message
                    )
                    {
                        text = message.Trim();
                        break;
                    }
                }
            }
        }
        catch (JsonException)
        {
            // not JSON: the text as it is
        }

        if (text.Length == 0 || text.StartsWith('<'))
        {
            // nothing, or an HTML page
            return null;
        }

        const int maxLength = 300;
        return text.Length <= maxLength ? text : text[..maxLength] + "…";
    }

    /// <summary>
    /// Sends a request for an id token and reads the token from a property of the JSON response.
    /// </summary>
    /// <param name="client">The HTTP client.</param>
    /// <param name="request">The request.</param>
    /// <param name="property">The response's property with the token.</param>
    /// <param name="ciSystem">The CI system's name, for errors.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal static async Task<string> RequestTokenAsync(
        HttpClient client,
        HttpRequestMessage request,
        string property,
        string ciSystem,
        CancellationToken cancellationToken
    )
    {
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new CliException(
                Globals.ExitCodes.ConnectionFailed,
                logMessage: true,
                $"Could not request the id token from {ciSystem}: {ex.Message}"
            );
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var reason = await ReadErrorAsync(response, cancellationToken);
                throw new CliException(
                    Globals.ExitCodes.AuthenticationFailed,
                    logMessage: true,
                    $"{ciSystem} refused the id token request ({(int)response.StatusCode} {response.ReasonPhrase})"
                        + (reason == null ? "." : $": {reason}")
                );
            }

            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                if (
                    document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty(property, out var value)
                    && value.GetString() is { Length: > 0 } token
                )
                {
                    return token;
                }
            }
            catch (JsonException)
            {
                // reported below
            }

            throw new CliException(
                Globals.ExitCodes.AuthenticationFailed,
                logMessage: true,
                $"{ciSystem} answered the id token request without a token."
            );
        }
    }

    /// <summary>
    /// The error for a variable the CI system didn't set.
    /// </summary>
    internal static CliException MissingVariable(string message) =>
        new(Globals.ExitCodes.InvalidArgument, logMessage: true, message);
}

/// <summary>
/// GitHub Actions: the token is requested from <c>ACTIONS_ID_TOKEN_REQUEST_URL</c> with
/// <c>ACTIONS_ID_TOKEN_REQUEST_TOKEN</c>, which the job only has with <c>permissions: id-token: write</c>.
/// </summary>
public sealed class GitHubTokenProvider : ICiTokenProvider
{
    public const string RequestUrlVariable = "ACTIONS_ID_TOKEN_REQUEST_URL";
    public const string RequestTokenVariable = "ACTIONS_ID_TOKEN_REQUEST_TOKEN";

    private readonly ICliEnvironment _environment;
    private readonly IHttpClientFactory _httpClientFactory;

    public GitHubTokenProvider(ICliEnvironment environment, IHttpClientFactory httpClientFactory)
    {
        _environment = environment;
        _httpClientFactory = httpClientFactory;
    }

    public string Name => CiTokenProviders.GitHub;

    public bool IsDetected() =>
        string.Equals(
            _environment.GetEnvironmentVariable("GITHUB_ACTIONS"),
            "true",
            StringComparison.OrdinalIgnoreCase
        );

    public async Task<string> GetTokenAsync(string audience, CancellationToken cancellationToken)
    {
        var url = _environment.GetEnvironmentVariable(RequestUrlVariable);
        var bearer = _environment.GetEnvironmentVariable(RequestTokenVariable);
        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(bearer))
        {
            throw CiTokenProviders.MissingVariable(
                $"GitHub Actions gives this job no id token ({RequestUrlVariable} isn't set): add "
                    + "`permissions: id-token: write` to the workflow or the job."
            );
        }

        var separator = url.Contains('?') ? '&' : '?';
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{url}{separator}audience={Uri.EscapeDataString(audience)}"
        );
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);

        return await CiTokenProviders.RequestTokenAsync(
            _httpClientFactory.CreateClient(CiTokenProviders.HttpClientName),
            request,
            "value",
            "GitHub Actions",
            cancellationToken
        );
    }
}

/// <summary>
/// GitLab CI/CD: the token is a variable of the job, declared in <c>.gitlab-ci.yml</c> under <c>id_tokens</c> with its
/// audience.
/// </summary>
public sealed class GitLabTokenProvider : ICiTokenProvider
{
    private readonly ICliEnvironment _environment;
    private readonly IOptions<AuthenticationOptions> _options;

    public GitLabTokenProvider(ICliEnvironment environment, IOptions<AuthenticationOptions> options)
    {
        _environment = environment;
        _options = options;
    }

    public string Name => CiTokenProviders.GitLab;

    public bool IsDetected() =>
        string.Equals(_environment.GetEnvironmentVariable("GITLAB_CI"), "true", StringComparison.OrdinalIgnoreCase);

    public Task<string> GetTokenAsync(string audience, CancellationToken cancellationToken)
    {
        var variable = string.IsNullOrWhiteSpace(_options.Value.FederatedTokenVariable)
            ? AuthenticationOptions.DefaultFederatedTokenVariable
            : _options.Value.FederatedTokenVariable.Trim();
        var token = _environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw CiTokenProviders.MissingVariable(
                $"The job has no id token in {variable}: declare it in .gitlab-ci.yml, e.g. "
                    + $"`id_tokens: {{ {variable}: {{ aud: {audience} }} }}`."
            );
        }

        return Task.FromResult(token.Trim());
    }
}

/// <summary>
/// Bitbucket Pipelines: a step has its id token in <c>BITBUCKET_STEP_OIDC_TOKEN</c> (OIDC is on unless the step sets
/// <c>oidc: false</c>), for the audiences of its <c>oidc: audiences</c> list, or the workspace's audience without one.
/// </summary>
public sealed class BitbucketTokenProvider : ICiTokenProvider
{
    public const string TokenVariable = "BITBUCKET_STEP_OIDC_TOKEN";

    private readonly ICliEnvironment _environment;

    public BitbucketTokenProvider(ICliEnvironment environment)
    {
        _environment = environment;
    }

    public string Name => CiTokenProviders.Bitbucket;

    public bool IsDetected() => !string.IsNullOrEmpty(_environment.GetEnvironmentVariable("BITBUCKET_BUILD_NUMBER"));

    public Task<string> GetTokenAsync(string audience, CancellationToken cancellationToken)
    {
        var token = _environment.GetEnvironmentVariable(TokenVariable);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw CiTokenProviders.MissingVariable(
                $"The step has no id token in {TokenVariable}: don't set `oidc: false` in bitbucket-pipelines.yml, "
                    + $"and list the credential's audience, e.g. `oidc: {{ audiences: [ {audience} ] }}`."
            );
        }

        return Task.FromResult(token.Trim());
    }
}

/// <summary>
/// TeamCity, with JetBrains' OIDC JWT plugin: the build feature <c>OIDC Token (in build parameters)</c> puts the build's
/// id token in the parameter <c>env.TEAMCITY_BUILD_OIDC_TOKEN</c>, an environment variable of the build steps, for the
/// audiences set in the feature.
/// </summary>
public sealed class TeamCityTokenProvider : ICiTokenProvider
{
    public const string TokenVariable = "TEAMCITY_BUILD_OIDC_TOKEN";

    private readonly ICliEnvironment _environment;

    public TeamCityTokenProvider(ICliEnvironment environment)
    {
        _environment = environment;
    }

    public string Name => CiTokenProviders.TeamCity;

    public bool IsDetected() => !string.IsNullOrEmpty(_environment.GetEnvironmentVariable("TEAMCITY_VERSION"));

    public Task<string> GetTokenAsync(string audience, CancellationToken cancellationToken)
    {
        var token = _environment.GetEnvironmentVariable(TokenVariable);
        if (string.IsNullOrWhiteSpace(token))
        {
            throw CiTokenProviders.MissingVariable(
                $"The build has no id token in {TokenVariable}: add the build feature \"OIDC Token (in build "
                    + $"parameters)\" of the OIDC JWT plugin with the parameter env.{TokenVariable} and the audience "
                    + $"{audience}."
            );
        }

        return Task.FromResult(token.Trim());
    }
}

/// <summary>
/// Azure Pipelines: the token is requested from <c>SYSTEM_OIDCREQUESTURI</c> for a service connection, with the job's
/// <c>System.AccessToken</c>, which a step only has when it maps it to <c>SYSTEM_ACCESSTOKEN</c>, and only for a connection
/// a task of the stage names. Its audience is <c>api://AzureADTokenExchange</c> (from an Entra ID tenant, that
/// application's ID), whatever the CLI asks for.
/// </summary>
public sealed class AzureDevOpsTokenProvider : ICiTokenProvider
{
    public const string RequestUriVariable = "SYSTEM_OIDCREQUESTURI";
    public const string AccessTokenVariable = "SYSTEM_ACCESSTOKEN";

    private readonly ICliEnvironment _environment;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<AuthenticationOptions> _options;

    public AzureDevOpsTokenProvider(
        ICliEnvironment environment,
        IHttpClientFactory httpClientFactory,
        IOptions<AuthenticationOptions> options
    )
    {
        _environment = environment;
        _httpClientFactory = httpClientFactory;
        _options = options;
    }

    public string Name => CiTokenProviders.AzureDevOps;

    public bool IsDetected() =>
        string.Equals(_environment.GetEnvironmentVariable("TF_BUILD"), "true", StringComparison.OrdinalIgnoreCase);

    public async Task<string> GetTokenAsync(string audience, CancellationToken cancellationToken)
    {
        var uri = _environment.GetEnvironmentVariable(RequestUriVariable);
        if (string.IsNullOrEmpty(uri))
        {
            throw CiTokenProviders.MissingVariable(
                $"Azure Pipelines gives this job no id token ({RequestUriVariable} isn't set)."
            );
        }

        var accessToken = _environment.GetEnvironmentVariable(AccessTokenVariable);
        if (string.IsNullOrEmpty(accessToken))
        {
            throw CiTokenProviders.MissingVariable(
                $"{AccessTokenVariable} isn't set: map it in the step, `env: {{ {AccessTokenVariable}: $(System.AccessToken) }}`."
            );
        }

        var serviceConnection = _options.Value.FederatedServiceConnection.Trim();
        if (string.IsNullOrEmpty(serviceConnection))
        {
            throw CiTokenProviders.MissingVariable(
                $"Azure Pipelines issues id tokens for a service connection: pass "
                    + $"{Globals.GlobalOptions.FederatedServiceConnection} or set "
                    + "Credible__Authentication__FederatedServiceConnection to its ID."
            );
        }

        var separator = uri.Contains('?') ? '&' : '?';
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{uri}{separator}api-version=7.1-preview.1&serviceConnectionId={Uri.EscapeDataString(serviceConnection)}"
        );
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new StringContent("", System.Text.Encoding.UTF8, "application/json");

        return await CiTokenProviders.RequestTokenAsync(
            _httpClientFactory.CreateClient(CiTokenProviders.HttpClientName),
            request,
            "oidcToken",
            "Azure Pipelines",
            cancellationToken
        );
    }
}
