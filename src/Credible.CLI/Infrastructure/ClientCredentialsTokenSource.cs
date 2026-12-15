using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Authentication;
using Duende.IdentityModel.Client;
using ClientAssertion = Credible.Shared.Authentication.ClientAssertion;
using DuendeClientAssertion = Duende.IdentityModel.Client.ClientAssertion;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// Access tokens of the client credentials flow: the client authenticates with a short-lived assertion signed with its
/// private key (<c>private_key_jwt</c>).
/// </summary>
public class ClientCredentialsTokenSource : ITokenSource
{
    private readonly IAuthenticationApiClient _apiClient;
    private readonly ILogger<ClientCredentialsTokenSource> _logger;
    private readonly IOptions<AuthenticationOptions> _options;
    private readonly TimeProvider _timeProvider;

    public ClientCredentialsTokenSource(
        IOptions<AuthenticationOptions> options,
        IAuthenticationApiClient apiClient,
        ILogger<ClientCredentialsTokenSource> logger,
        TimeProvider timeProvider
    )
    {
        _options = options;
        _apiClient = apiClient;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task<AccessToken> RequestAccessTokenAsync(CancellationToken cancellationToken)
    {
        var options = _options.Value;
        if (string.IsNullOrEmpty(options.ClientId) || string.IsNullOrEmpty(options.ClientKey))
        {
            // one of them alone: a client was meant, so the user's login isn't used instead
            _logger.LogError(
                "Incomplete client credentials: pass both {clientId} and {clientKey}, or set both environment variables "
                    + "Credible__Authentication__ClientId and Credible__Authentication__ClientKey; in a CI job, "
                    + "{federated} authenticates the client without a key.",
                Globals.GlobalOptions.ClientId,
                Globals.GlobalOptions.ClientKey,
                Globals.GlobalOptions.Federated
            );
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        using var key = LoadKey(options.ClientKey);

        var requestedAt = _timeProvider.GetUtcNow();
        var discoveryResponse = await Discovery.GetAsync(_apiClient, cancellationToken);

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
        var tokenResponse = await _apiClient.RequestClientCredentialsTokenAsync(tokenRequest, cancellationToken);

        return AccessToken.From(tokenResponse, requestedAt);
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
