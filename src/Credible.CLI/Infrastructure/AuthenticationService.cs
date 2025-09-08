using Credible.CLI.Configuration;
using Duende.IdentityModel.Client;

namespace Credible.CLI.Infrastructure;

public class AuthenticationService : IAuthenticationService
{
    private readonly ILogger<AuthenticationService> _logger;
    private readonly IOptions<AuthenticationOptions> _options;
    private readonly IOptions<ServerOptions> _serverOptions;

    public AuthenticationService(IOptions<AuthenticationOptions> options, IOptions<ServerOptions> serverOptions, ILogger<AuthenticationService> logger)
    {
        _options = options;
        _serverOptions = serverOptions;
        _logger = logger;
    }

    public async Task<string> GetAccessTokenAsync()
    {
        using var client = new HttpClient();
        client.BaseAddress = new Uri(_serverOptions.Value.Url);

        var discoveryResponse = await client.GetDiscoveryDocumentAsync();
        if (discoveryResponse.IsError)
        {
            _logger.LogError("Could not connect to the authentication endpoint: {error}", discoveryResponse.Error);
            _logger.LogDebug("Error connecting to the discovery URL. Error: {error}, Response: {@response}", discoveryResponse.Error, discoveryResponse);
            throw new CliException(Globals.ExitCodes.ConnectionFailed);
        }

        var tokenRequest = new ClientCredentialsTokenRequest
        {
            Address = discoveryResponse.TokenEndpoint,
            ClientId = _options.Value.ClientId,
            ClientSecret = _options.Value.ClientSecret,
            Scope = SharedGlobals.Scopes.Api
        };
        var tokenResponse = await client.RequestClientCredentialsTokenAsync(tokenRequest);

        if (tokenResponse.IsError)
        {
            _logger.LogError("Authentication failed: {error}", tokenResponse.Error);
            _logger.LogDebug("Error while getting the access token. Error: {error}, Response: {@response}", tokenResponse.Error, tokenResponse);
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
