using Duende.IdentityModel.Client;

namespace Credible.CLI.Api;

public class AuthenticationApiClient : IAuthenticationApiClient
{
    private readonly HttpClient _httpClient;

    public AuthenticationApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<DiscoveryDocumentResponse> GetDiscoveryDocumentAsync()
    {
        return _httpClient.GetDiscoveryDocumentAsync();
    }

    public Task<TokenResponse> RequestClientCredentialsTokenAsync(ClientCredentialsTokenRequest request)
    {
        return _httpClient.RequestClientCredentialsTokenAsync(request);
    }
}
