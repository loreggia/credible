using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Duende.IdentityModel.Client;

namespace Credible.CLI.Infrastructure;

public class AuthenticationService : IAuthenticationService
{
    private readonly IAuthenticationApiClient _apiClient;
    private readonly ILogger<AuthenticationService> _logger;
    private readonly IOptions<AuthenticationOptions> _options;

    public AuthenticationService(
        IOptions<AuthenticationOptions> options,
        IAuthenticationApiClient apiClient,
        ILogger<AuthenticationService> logger
    )
    {
        _options = options;
        _apiClient = apiClient;
        _logger = logger;
    }

    public async Task<string> GetAccessTokenAsync()
    {
        if (string.IsNullOrEmpty(_options.Value.ClientId) || string.IsNullOrEmpty(_options.Value.ClientSecret))
        {
            _logger.LogError(
                "No client credentials configured: pass {clientId} and {clientSecret}, or set the environment variables "
                    + "Credible__Authentication__ClientId and Credible__Authentication__ClientSecret.",
                Globals.GlobalOptions.ClientId,
                Globals.GlobalOptions.ClientSecret
            );
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        var discoveryResponse = await _apiClient.GetDiscoveryDocumentAsync();
        if (discoveryResponse.IsError)
        {
            _logger.LogError("Could not connect to the authentication endpoint: {error}", discoveryResponse.Error);
            _logger.LogDebug(
                "Error connecting to the discovery URL. Error: {error}, Response: {@response}",
                discoveryResponse.Error,
                discoveryResponse
            );
            throw new CliException(Globals.ExitCodes.ConnectionFailed);
        }

        var tokenRequest = new ClientCredentialsTokenRequest
        {
            Address = discoveryResponse.TokenEndpoint,
            ClientId = _options.Value.ClientId,
            ClientSecret = _options.Value.ClientSecret,
            Scope = SharedGlobals.Scopes.Api,
        };
        var tokenResponse = await _apiClient.RequestClientCredentialsTokenAsync(tokenRequest);

        if (tokenResponse.IsError)
        {
            // e.g. "The specified client credentials are invalid." instead of just "invalid_client"
            _logger.LogError("Authentication failed: {error}", tokenResponse.ErrorDescription ?? tokenResponse.Error);
            _logger.LogDebug(
                "Error while getting the access token. Error: {error}, Response: {@response}",
                tokenResponse.Error,
                tokenResponse
            );
            throw new CliException(Globals.ExitCodes.AuthenticationFailed);
        }

        if (string.IsNullOrEmpty(tokenResponse.AccessToken))
        {
            _logger.LogError("Received empty access token response.");
            _logger.LogDebug("Token response: {@response}", tokenResponse);
            throw new CliException(Globals.ExitCodes.AuthenticationFailed);
        }

        return tokenResponse.AccessToken;
    }
}
