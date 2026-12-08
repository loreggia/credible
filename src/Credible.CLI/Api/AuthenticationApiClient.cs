using Duende.IdentityModel.Client;

namespace Credible.CLI.Api;

public class AuthenticationApiClient : IAuthenticationApiClient
{
    private readonly HttpClient _httpClient;

    public AuthenticationApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<DiscoveryDocumentResponse> GetDiscoveryDocumentAsync(CancellationToken cancellationToken = default)
    {
        return _httpClient.GetDiscoveryDocumentAsync(cancellationToken: cancellationToken);
    }

    public Task<TokenResponse> RequestClientCredentialsTokenAsync(
        ClientCredentialsTokenRequest request,
        CancellationToken cancellationToken = default
    )
    {
        return _httpClient.RequestClientCredentialsTokenAsync(request, cancellationToken);
    }

    public Task<TokenResponse> RequestAuthorizationCodeTokenAsync(
        AuthorizationCodeTokenRequest request,
        CancellationToken cancellationToken = default
    ) => _httpClient.RequestAuthorizationCodeTokenAsync(request, cancellationToken);

    public Task<DeviceAuthorizationResponse> RequestDeviceAuthorizationAsync(
        DeviceAuthorizationRequest request,
        CancellationToken cancellationToken = default
    ) => _httpClient.RequestDeviceAuthorizationAsync(request, cancellationToken);

    public Task<TokenResponse> RequestDeviceTokenAsync(
        DeviceTokenRequest request,
        CancellationToken cancellationToken = default
    ) => _httpClient.RequestDeviceTokenAsync(request, cancellationToken);

    public Task<TokenResponse> RequestRefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default
    ) => _httpClient.RequestRefreshTokenAsync(request, cancellationToken);

    public Task<TokenRevocationResponse> RevokeTokenAsync(
        TokenRevocationRequest request,
        CancellationToken cancellationToken = default
    ) => _httpClient.RevokeTokenAsync(request, cancellationToken);
}
