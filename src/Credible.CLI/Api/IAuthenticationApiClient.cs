using Duende.IdentityModel.Client;

namespace Credible.CLI.Api;

/// <summary>
/// The server's OpenID Connect endpoints, without authentication.
/// </summary>
public interface IAuthenticationApiClient
{
    Task<DiscoveryDocumentResponse> GetDiscoveryDocumentAsync(CancellationToken cancellationToken = default);

    Task<TokenResponse> RequestClientCredentialsTokenAsync(
        ClientCredentialsTokenRequest request,
        CancellationToken cancellationToken = default
    );

    Task<TokenResponse> RequestAuthorizationCodeTokenAsync(
        AuthorizationCodeTokenRequest request,
        CancellationToken cancellationToken = default
    );

    Task<DeviceAuthorizationResponse> RequestDeviceAuthorizationAsync(
        DeviceAuthorizationRequest request,
        CancellationToken cancellationToken = default
    );

    Task<TokenResponse> RequestDeviceTokenAsync(
        DeviceTokenRequest request,
        CancellationToken cancellationToken = default
    );

    Task<TokenResponse> RequestRefreshTokenAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken = default
    );

    Task<TokenRevocationResponse> RevokeTokenAsync(
        TokenRevocationRequest request,
        CancellationToken cancellationToken = default
    );
}
