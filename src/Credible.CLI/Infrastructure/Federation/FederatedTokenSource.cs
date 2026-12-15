using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Duende.IdentityModel.Client;
using ClientAssertion = Credible.Shared.Authentication.ClientAssertion;
using DuendeClientAssertion = Duende.IdentityModel.Client.ClientAssertion;

namespace Credible.CLI.Infrastructure.Federation;

/// <summary>
/// Access tokens of the client credentials flow, with the CI job's OIDC id token as the client assertion instead of one
/// signed with a key (workload identity federation): the server trusts the token when it matches one of the client's
/// federated credentials.
/// </summary>
public class FederatedTokenSource : ITokenSource
{
    private readonly IAuthenticationApiClient _apiClient;
    private readonly IOptions<AuthenticationOptions> _options;
    private readonly IReadOnlyList<ICiTokenProvider> _providers;
    private readonly TimeProvider _timeProvider;

    public FederatedTokenSource(
        IOptions<AuthenticationOptions> options,
        IEnumerable<ICiTokenProvider> providers,
        IAuthenticationApiClient apiClient,
        TimeProvider timeProvider
    )
    {
        _options = options;
        _providers = providers.ToList();
        _apiClient = apiClient;
        _timeProvider = timeProvider;
    }

    /// <summary>
    /// The CI system to get the id token from: the one <see cref="AuthenticationOptions.Federated"/> names, or for
    /// <c>auto</c> the one the CLI runs in; null when federation isn't used, or <c>auto</c> found no CI system.
    /// </summary>
    /// <exception cref="CliException">The name isn't one of the providers.</exception>
    public ICiTokenProvider? ResolveProvider()
    {
        var name = _options.Value.Federated.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (string.Equals(name, CiTokenProviders.Auto, StringComparison.OrdinalIgnoreCase))
        {
            return _providers.FirstOrDefault(p => p.IsDetected());
        }

        return _providers.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new CliException(
                Globals.ExitCodes.InvalidArgument,
                logMessage: true,
                $"Unknown CI system '{name}' for {Globals.GlobalOptions.Federated}: use "
                    + $"{string.Join(", ", CiTokenProviders.Names)}."
            );
    }

    public async Task<AccessToken> RequestAccessTokenAsync(CancellationToken cancellationToken)
    {
        var options = _options.Value;
        var provider = ResolveProvider()
            ?? throw new CliException(
                Globals.ExitCodes.InvalidArgument,
                logMessage: true,
                "No CI system detected for federated authentication."
            );

        if (string.IsNullOrEmpty(options.ClientId))
        {
            throw new CliException(
                Globals.ExitCodes.InvalidArgument,
                logMessage: true,
                $"Federated authentication needs the client's ID: pass {Globals.GlobalOptions.ClientId} or set "
                    + "Credible__Authentication__ClientId."
            );
        }

        var requestedAt = _timeProvider.GetUtcNow();
        var discoveryResponse = await Discovery.GetAsync(_apiClient, cancellationToken);

        // the server's issuer unless the credential expects another audience
        var audience = string.IsNullOrWhiteSpace(options.FederatedAudience)
            ? discoveryResponse.Issuer!
            : options.FederatedAudience.Trim();
        var idToken = await provider.GetTokenAsync(audience, cancellationToken);

        var tokenRequest = new ClientCredentialsTokenRequest
        {
            Address = discoveryResponse.TokenEndpoint,
            ClientId = options.ClientId,
            ClientAssertion = new DuendeClientAssertion { Type = ClientAssertion.AssertionType, Value = idToken },
            ClientCredentialStyle = ClientCredentialStyle.PostBody,
            Scope = SharedGlobals.Scopes.Api,
        };
        var tokenResponse = await _apiClient.RequestClientCredentialsTokenAsync(tokenRequest, cancellationToken);

        return AccessToken.From(tokenResponse, requestedAt);
    }
}
