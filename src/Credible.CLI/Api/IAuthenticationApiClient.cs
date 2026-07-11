using Duende.IdentityModel.Client;

namespace Credible.CLI.Api;

public interface IAuthenticationApiClient
{
    Task<DiscoveryDocumentResponse> GetDiscoveryDocumentAsync();

    Task<TokenResponse> RequestClientCredentialsTokenAsync(ClientCredentialsTokenRequest request);
}
