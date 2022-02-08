using System.Net.Http.Headers;
using Credible.Shared;
using IdentityModel.Client;
using Microsoft.Extensions.Logging;

namespace Credible.CLI.Infrastructure;

public class AuthenticationService
{
    private readonly ILogger<AuthenticationService> _logger;

    public AuthenticationService(ILogger<AuthenticationService> logger)
    {
        _logger = logger;
    }

    public async Task AuthenticateClientAsync(HttpClient client)
    {
        var discoveryResponse = await client.GetDiscoveryDocumentAsync();
        if (discoveryResponse.IsError)
        {
            _logger.LogError("Error connecting to the discovery URL. Error: {error}, Response: {@response}", discoveryResponse.Error, discoveryResponse);
            throw new ApplicationException("Error connecting to the discovery URL.");
        }

        var tokenRequest = new ClientCredentialsTokenRequest
        {
            Address = discoveryResponse.TokenEndpoint,
            ClientId = "6ff68ae5-2342-4ce3-be0f-188c290f95cb",
            ClientSecret = "ed629dc6-978f-4dab-a8cc-23d4eddf7df7",
            Scope = $"{Globals.Scopes.Api}"
        };
        var tokenResponse = await client.RequestClientCredentialsTokenAsync(tokenRequest);

        if (tokenResponse.IsError)
        {
            _logger.LogError("Error while getting the access token. Error: {error}, Response: {@response}", tokenResponse.Error, tokenResponse);
            throw new ApplicationException("Error getting the access token.");
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenResponse.AccessToken);
    }
}
