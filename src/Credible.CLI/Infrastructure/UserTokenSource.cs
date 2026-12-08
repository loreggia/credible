using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Login;
using Duende.IdentityModel;
using Duende.IdentityModel.Client;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// The user's login on the server (<c>credible login</c>): its access tokens, the stored one while it's valid, else a
/// new one for the stored refresh token; storing a new login, and revoking one. The server replaces the refresh token
/// on each use, so the new one is stored, with the access token for the following commands.
/// </summary>
public class UserTokenSource : ITokenSource
{
    /// <summary>
    /// How long a request of the login (a refresh, a revocation) may take: a refresh is made while the logins are
    /// locked, so it ends before other commands stop waiting for them (<see cref="FileLock.Timeout"/>).
    /// </summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

    private readonly IAuthenticationApiClient _apiClient;
    private readonly ICredentialStore _credentials;
    private readonly ILogger<UserTokenSource> _logger;
    private readonly IOptions<ServerOptions> _serverOptions;
    private readonly TimeProvider _timeProvider;

    public UserTokenSource(
        IOptions<ServerOptions> serverOptions,
        ICredentialStore credentials,
        IAuthenticationApiClient apiClient,
        ILogger<UserTokenSource> logger,
        TimeProvider timeProvider
    )
    {
        _serverOptions = serverOptions;
        _credentials = credentials;
        _apiClient = apiClient;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    private string Server => _serverOptions.Value.Url;

    public async Task<AccessToken> RequestAccessTokenAsync(CancellationToken cancellationToken)
    {
        var login = _credentials.Get(Server) ?? throw AuthenticationService.NotSignedIn(Server);
        if (GetValidAccessToken(login) is { } stored)
        {
            return stored;
        }

        // refreshed while no other command uses the login: the server replaces the refresh token, and using the old
        // one again revokes the login
        var refreshed = await _credentials.UpdateAsync(
            Server,
            async current =>
            {
                if (current == null)
                {
                    throw AuthenticationService.NotSignedIn(Server);
                }

                // another command may have refreshed it meanwhile
                if (GetValidAccessToken(current) != null)
                {
                    return current;
                }

                var requestedAt = _timeProvider.GetUtcNow();
                var tokenResponse = await RefreshAsync(current.RefreshToken);
                // null: the server no longer accepts the login, so it's removed
                return tokenResponse == null ? null : ToLogin(tokenResponse, current.RefreshToken, requestedAt);
            },
            cancellationToken
        );

        return refreshed is { AccessToken: { } token, AccessTokenExpiresAt: { } expiresAt }
            ? new AccessToken(token, expiresAt)
            : throw new CliException(
                Globals.ExitCodes.AuthenticationFailed,
                logMessage: true,
                $"The login on {Server} has expired or was revoked: run `credible {Globals.Commands.Login}` again."
            );
    }

    /// <summary>
    /// Stores the tokens of a new login on the server in place of the previous login, whose refresh token is revoked
    /// so it doesn't stay valid on the server; the new login counts even if that fails.
    /// </summary>
    /// <param name="tokenResponse">The token response of the login.</param>
    /// <param name="requestedAt">When the tokens were requested, for the access token's expiry.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async Task StoreAsync(
        TokenResponse tokenResponse,
        DateTimeOffset requestedAt,
        CancellationToken cancellationToken
    )
    {
        var login = ToLogin(tokenResponse, null, requestedAt);
        var previous = await _credentials.SetAsync(Server, login, CancellationToken.None);
        if (previous == null || previous.RefreshToken == login.RefreshToken)
        {
            return;
        }

        try
        {
            await RevokeAsync(previous.RefreshToken, cancellationToken);
        }
        catch (CliException ex)
        {
            _logger.LogDebug("The previous login could not be revoked: {error}", ex.Message);
        }
    }

    /// <summary>
    /// Revokes a refresh token on the server. Fails with <see cref="Globals.ExitCodes.ConnectionFailed"/> if the server
    /// can't be reached, else with <see cref="Globals.ExitCodes.AuthenticationFailed"/> if it refuses.
    /// </summary>
    /// <param name="refreshToken">The refresh token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var response = await WithTimeoutAsync(
            async timeout =>
            {
                var discovery = await Discovery.GetAsync(_apiClient, timeout);
                return await _apiClient.RevokeTokenAsync(
                    new TokenRevocationRequest
                    {
                        Address = discovery.RevocationEndpoint,
                        ClientId = SharedGlobals.CliClientId,
                        ClientCredentialStyle = ClientCredentialStyle.PostBody,
                        Token = refreshToken,
                        TokenTypeHint = OidcConstants.TokenTypes.RefreshToken,
                    },
                    timeout
                );
            },
            cancellationToken
        );
        if (response.IsError)
        {
            throw new CliException(
                response.ErrorType == ResponseErrorType.Exception
                    ? Globals.ExitCodes.ConnectionFailed
                    : Globals.ExitCodes.AuthenticationFailed,
                logMessage: true,
                $"The server did not revoke the login: {response.Error}"
            );
        }
    }

    private AccessToken? GetValidAccessToken(StoredLogin login) =>
        login.AccessToken is { Length: > 0 } token
        && login.AccessTokenExpiresAt is { } expiresAt
        && expiresAt - _timeProvider.GetUtcNow() > AccessToken.ExpiryMargin
            ? new AccessToken(token, expiresAt)
            : null;

    /// <summary>
    /// Requests new tokens for the refresh token; null if the server no longer accepts it (expired, revoked, or the user
    /// may no longer sign in). It isn't cancelled with the command (only after <see cref="RequestTimeout"/>): the server
    /// replaces the refresh token, so a response that arrives as the command is cancelled must still be stored, as the
    /// old token used again would revoke the login.
    /// </summary>
    private async Task<TokenResponse?> RefreshAsync(string refreshToken)
    {
        var tokenResponse = await WithTimeoutAsync(
            async timeout =>
            {
                var discoveryResponse = await Discovery.GetAsync(_apiClient, timeout);
                return await _apiClient.RequestRefreshTokenAsync(
                    new RefreshTokenRequest
                    {
                        Address = discoveryResponse.TokenEndpoint,
                        ClientId = SharedGlobals.CliClientId,
                        ClientCredentialStyle = ClientCredentialStyle.PostBody,
                        RefreshToken = refreshToken,
                    },
                    timeout
                );
            },
            CancellationToken.None
        );
        return tokenResponse.Error == OidcConstants.TokenErrors.InvalidGrant ? null : tokenResponse;
    }

    /// <summary>
    /// Runs a request of the login, failing with <see cref="Globals.ExitCodes.ConnectionFailed"/> if it takes longer
    /// than <see cref="RequestTimeout"/>.
    /// </summary>
    private static async Task<T> WithTimeoutAsync<T>(
        Func<CancellationToken, Task<T>> request,
        CancellationToken cancellationToken
    )
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            return await request(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CliException(
                Globals.ExitCodes.ConnectionFailed,
                logMessage: true,
                $"The server didn't answer within {RequestTimeout.TotalSeconds} seconds."
            );
        }
    }

    /// <summary>
    /// The login of a token response; fails like <see cref="AccessToken.From(TokenResponse, DateTimeOffset)"/>, and
    /// without a refresh token.
    /// </summary>
    /// <param name="tokenResponse">The token response.</param>
    /// <param name="previousRefreshToken">The refresh token to keep if the response has none.</param>
    /// <param name="requestedAt">When the tokens were requested, for the access token's expiry.</param>
    private static StoredLogin ToLogin(
        TokenResponse tokenResponse,
        string? previousRefreshToken,
        DateTimeOffset requestedAt
    )
    {
        var accessToken = AccessToken.From(tokenResponse, requestedAt);
        var refreshToken = tokenResponse.RefreshToken ?? previousRefreshToken;
        if (string.IsNullOrEmpty(refreshToken))
        {
            throw new CliException(
                Globals.ExitCodes.AuthenticationFailed,
                logMessage: true,
                "The server sent no refresh token, so the login can't be kept."
            );
        }

        return new StoredLogin
        {
            RefreshToken = refreshToken,
            AccessToken = accessToken.Value,
            AccessTokenExpiresAt = accessToken.ExpiresAt,
        };
    }
}
