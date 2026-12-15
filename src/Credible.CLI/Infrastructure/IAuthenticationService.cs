using Duende.IdentityModel.Client;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// The access tokens for the API, from the configured client credentials or else from the user's
/// <c>credible login</c>.
/// </summary>
public interface IAuthenticationService
{
    /// <summary>
    /// How the CLI authenticates; fails with <see cref="Globals.ExitCodes.InvalidArgument"/> if it can't.
    /// </summary>
    AuthenticationMethod GetMethod();

    /// <summary>
    /// An access token, reused until shortly before it expires.
    /// </summary>
    Task<AccessToken> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}

public enum AuthenticationMethod
{
    /// <summary>
    /// A client's id and key (options or environment variables), e.g. in a pipeline.
    /// </summary>
    ClientCredentials,

    /// <summary>
    /// A client's id and the CI job's OIDC id token instead of a key (<c>--federated</c>).
    /// </summary>
    Federated,

    /// <summary>
    /// The user's login on the server, from <c>credible login</c>.
    /// </summary>
    UserLogin,
}

/// <summary>
/// An access token and when it expires.
/// </summary>
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt)
{
    /// <summary>
    /// How long before its expiry a token is replaced, so it doesn't expire on the way to the server.
    /// </summary>
    public static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long a token without <c>expires_in</c> is used.
    /// </summary>
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The token of a token response requested at <paramref name="requestedAt"/>.
    /// </summary>
    public static AccessToken From(string value, int expiresIn, DateTimeOffset requestedAt) =>
        new(value, requestedAt + (expiresIn > 0 ? TimeSpan.FromSeconds(expiresIn) : DefaultLifetime));

    /// <summary>
    /// The token of a token response requested at <paramref name="requestedAt"/>. An error fails with
    /// <see cref="Globals.ExitCodes.ConnectionFailed"/> if the server couldn't be reached, else, like a response without
    /// a token, with <see cref="Globals.ExitCodes.AuthenticationFailed"/>.
    /// </summary>
    public static AccessToken From(TokenResponse response, DateTimeOffset requestedAt)
    {
        if (response.IsError)
        {
            throw response.ErrorType == ResponseErrorType.Exception
                ? new CliException(
                    Globals.ExitCodes.ConnectionFailed,
                    logMessage: true,
                    $"Could not connect to the token endpoint: {response.Error}"
                )
                // e.g. "The specified client credentials are invalid." instead of just "invalid_client"
                : new CliException(
                    Globals.ExitCodes.AuthenticationFailed,
                    logMessage: true,
                    $"Authentication failed: {response.ErrorDescription ?? response.Error}"
                );
        }

        if (string.IsNullOrEmpty(response.AccessToken))
        {
            throw new CliException(
                Globals.ExitCodes.AuthenticationFailed,
                logMessage: true,
                "The server sent no access token."
            );
        }

        return From(response.AccessToken, response.ExpiresIn, requestedAt);
    }

    /// <summary>
    /// When the token is replaced: shortly before it expires, or halfway for a short-lived token, which is still used
    /// once.
    /// </summary>
    public DateTimeOffset GetRenewAt(DateTimeOffset requestedAt)
    {
        var lifetime = ExpiresAt - requestedAt;
        return requestedAt + (lifetime > ExpiryMargin * 2 ? lifetime - ExpiryMargin : lifetime / 2);
    }
}

/// <summary>
/// Gets new access tokens one way, see <see cref="AuthenticationMethod"/>.
/// </summary>
public interface ITokenSource
{
    Task<AccessToken> RequestAccessTokenAsync(CancellationToken cancellationToken);
}
