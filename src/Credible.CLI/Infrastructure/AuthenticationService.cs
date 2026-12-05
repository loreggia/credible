using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Authentication;
using Duende.IdentityModel.Client;
using ClientAssertion = Credible.Shared.Authentication.ClientAssertion;
using DuendeClientAssertion = Duende.IdentityModel.Client.ClientAssertion;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// Gets the access tokens of the client credentials flow. A token is reused until shortly before it expires, so a
/// command that makes several API calls authenticates once.
/// </summary>
public class AuthenticationService : IAuthenticationService
{
    /// <summary>
    /// How long before its expiry a token is replaced, so it doesn't expire on the way to the server.
    /// </summary>
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long a token without <c>expires_in</c> is reused.
    /// </summary>
    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly IAuthenticationApiClient _apiClient;
    private readonly ILogger<AuthenticationService> _logger;
    private readonly IOptions<AuthenticationOptions> _options;
    private readonly TimeProvider _timeProvider;

    public AuthenticationService(
        IOptions<AuthenticationOptions> options,
        IAuthenticationApiClient apiClient,
        ILogger<AuthenticationService> logger,
        TimeProvider timeProvider
    )
    {
        _options = options;
        _apiClient = apiClient;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    private string? _accessToken;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetAccessTokenAsync()
    {
        await _lock.WaitAsync();
        try
        {
            if (_accessToken == null || _timeProvider.GetUtcNow() >= _expiresAt)
            {
                var requestedAt = _timeProvider.GetUtcNow();
                var (accessToken, expiresIn) = await RequestAccessTokenAsync();
                var lifetime = expiresIn > 0 ? TimeSpan.FromSeconds(expiresIn) : DefaultLifetime;
                _accessToken = accessToken;
                // a short-lived token is still used once
                _expiresAt = requestedAt + (lifetime > ExpiryMargin * 2 ? lifetime - ExpiryMargin : lifetime / 2);
            }

            return _accessToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<(string AccessToken, int ExpiresIn)> RequestAccessTokenAsync()
    {
        var options = _options.Value;
        if (string.IsNullOrEmpty(options.ClientId) || string.IsNullOrEmpty(options.ClientKey))
        {
            _logger.LogError(
                "No client credentials configured: pass {clientId} and {clientKey}, or set the environment variables "
                    + "Credible__Authentication__ClientId and Credible__Authentication__ClientKey.",
                Globals.GlobalOptions.ClientId,
                Globals.GlobalOptions.ClientKey
            );
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        using var key = LoadKey(options.ClientKey);

        var discoveryResponse = await _apiClient.GetDiscoveryDocumentAsync();
        if (discoveryResponse.IsError)
        {
            _logger.LogError("Could not connect to the authentication endpoint: {error}", discoveryResponse.Error);
            _logger.LogDebug(
                "Error connecting to the discovery URL. Error: {error}, Response: {@response}",
                discoveryResponse.Error,
                discoveryResponse
            );
            throw new CliException(Globals.ExitCodes.ConnectionFailed);
        }

        // private_key_jwt: a short-lived assertion signed with the client's key instead of a secret; its audience is the
        // server's issuer
        var assertion = ClientAssertion.Create(
            key,
            options.ClientId,
            // Duende validates the discovery document, which includes the issuer
            discoveryResponse.Issuer!,
            _timeProvider.GetUtcNow()
        );
        var tokenRequest = new ClientCredentialsTokenRequest
        {
            Address = discoveryResponse.TokenEndpoint,
            ClientId = options.ClientId,
            ClientAssertion = new DuendeClientAssertion { Type = ClientAssertion.AssertionType, Value = assertion },
            ClientCredentialStyle = ClientCredentialStyle.PostBody,
            Scope = SharedGlobals.Scopes.Api,
        };
        var tokenResponse = await _apiClient.RequestClientCredentialsTokenAsync(tokenRequest);

        if (tokenResponse.IsError)
        {
            // e.g. "The specified client credentials are invalid." instead of just "invalid_client"
            _logger.LogError("Authentication failed: {error}", tokenResponse.ErrorDescription ?? tokenResponse.Error);
            _logger.LogDebug(
                "Error while getting the access token. Error: {error}, Response: {@response}",
                tokenResponse.Error,
                tokenResponse
            );
            throw new CliException(Globals.ExitCodes.AuthenticationFailed);
        }

        if (string.IsNullOrEmpty(tokenResponse.AccessToken))
        {
            _logger.LogError("Received empty access token response.");
            _logger.LogDebug("Token response: {@response}", tokenResponse);
            throw new CliException(Globals.ExitCodes.AuthenticationFailed);
        }

        return (tokenResponse.AccessToken, tokenResponse.ExpiresIn);
    }

    /// <summary>
    /// Reads the client's private key from PEM, or from the PEM file the value names.
    /// </summary>
    /// <param name="value">The PEM text or a file path.</param>
    private ClientKey LoadKey(string value)
    {
        var pem = value;
        if (!value.TrimStart().StartsWith("-----BEGIN", StringComparison.Ordinal))
        {
            if (!File.Exists(value))
            {
                // never log the value: it may be the private key in a form that isn't PEM (base64, quoted, JWK)
                _logger.LogError(
                    "The client key is neither PEM text nor the path of an existing file; pass the private key as PEM or the path of a PEM file."
                );
                throw new CliException(Globals.ExitCodes.InvalidArgument);
            }

            pem = File.ReadAllText(value);
        }

        ClientKey key;
        try
        {
            key = ClientKey.ImportPem(pem);
        }
        catch (FormatException ex)
        {
            _logger.LogError("The client key is invalid: {error}", ex.Message);
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        if (!key.HasPrivateKey)
        {
            key.Dispose();
            _logger.LogError("The client key is a public key; pass the client's private key.");
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        return key;
    }
}
