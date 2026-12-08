using Credible.CLI.Configuration;
using Credible.CLI.Login;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// Chooses how the CLI authenticates and reuses the access token until shortly before it expires, so a command that
/// makes several API calls authenticates once. A client's id or key (options or environment variables, the pipeline
/// case) wins; otherwise the user's login on the server from <c>credible login</c> is used.
/// </summary>
public class AuthenticationService : IAuthenticationService
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ClientCredentialsTokenSource _clientCredentials;
    private readonly ICredentialStore _credentials;
    private readonly IOptions<AuthenticationOptions> _options;
    private readonly IOptions<ServerOptions> _serverOptions;
    private readonly TimeProvider _timeProvider;
    private readonly UserTokenSource _userLogin;

    public AuthenticationService(
        IOptions<AuthenticationOptions> options,
        IOptions<ServerOptions> serverOptions,
        ICredentialStore credentials,
        ClientCredentialsTokenSource clientCredentials,
        UserTokenSource userLogin,
        TimeProvider timeProvider
    )
    {
        _options = options;
        _serverOptions = serverOptions;
        _credentials = credentials;
        _clientCredentials = clientCredentials;
        _userLogin = userLogin;
        _timeProvider = timeProvider;
    }

    private AccessToken? _accessToken;
    private DateTimeOffset _renewAt;

    public AuthenticationMethod GetMethod()
    {
        var options = _options.Value;
        if (!string.IsNullOrEmpty(options.ClientId) || !string.IsNullOrEmpty(options.ClientKey))
        {
            return AuthenticationMethod.ClientCredentials;
        }

        if (_credentials.Get(_serverOptions.Value.Url) != null)
        {
            return AuthenticationMethod.UserLogin;
        }

        throw NotSignedIn(_serverOptions.Value.Url);
    }

    /// <summary>
    /// There's neither a client nor a login for the server: how to sign in.
    /// </summary>
    public static CliException NotSignedIn(string server) =>
        new(
            Globals.ExitCodes.InvalidArgument,
            logMessage: true,
            $"Not signed in to {server}: run `credible {Globals.Commands.Login}`, or for a client set "
                + "Credible__Authentication__ClientId and Credible__Authentication__ClientKey (or pass "
                + $"{Globals.GlobalOptions.ClientId} and {Globals.GlobalOptions.ClientKey})."
        );

    public async Task<AccessToken> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_accessToken == null || _timeProvider.GetUtcNow() >= _renewAt)
            {
                var requestedAt = _timeProvider.GetUtcNow();
                ITokenSource source = GetMethod() switch
                {
                    AuthenticationMethod.ClientCredentials => _clientCredentials,
                    _ => _userLogin,
                };
                _accessToken = await source.RequestAccessTokenAsync(cancellationToken);
                _renewAt = _accessToken.GetRenewAt(requestedAt);
            }

            return _accessToken;
        }
        finally
        {
            _lock.Release();
        }
    }
}
