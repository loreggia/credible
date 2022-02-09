using System.Net.Http.Headers;
using IdentityModel.Client;

namespace Credible.CLI.Infrastructure;

public class AuthenticationService
{
    private readonly IOptions<AuthenticationOptions> _options;
    private readonly ILogger<AuthenticationService> _logger;

    public AuthenticationService(IOptions<AuthenticationOptions> options, ILogger<AuthenticationService> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task AuthenticateClientAsync(HttpClient client)
    {
        var discoveryResponse = await client.GetDiscoveryDocumentAsync();
        if (discoveryResponse.IsError)
        {
            _logger.LogError("Could not connect to the authentication endpoint: {error}", discoveryResponse.Error);
            _logger.LogDebug("Error connecting to the discovery URL. Error: {error}, Response: {@response}", discoveryResponse.Error, discoveryResponse);
            throw new CliException(ReturnCode.ConnectionFailed);
        }

        var tokenRequest = new ClientCredentialsTokenRequest
        {
            Address = discoveryResponse.TokenEndpoint,
            ClientId = _options.Value.ClientId,
            ClientSecret = _options.Value.ClientSecret,
            Scope = Shared.Globals.Scopes.Api
        };
        var tokenResponse = await client.RequestClientCredentialsTokenAsync(tokenRequest);

        if (tokenResponse.IsError)
        {
            _logger.LogError("Authentication failed: {error}", tokenResponse.Error);
            _logger.LogDebug("Error while getting the access token. Error: {error}, Response: {@response}", tokenResponse.Error, tokenResponse);
            throw new CliException(ReturnCode.AuthenticationFailed);
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenResponse.AccessToken);
    }
}
