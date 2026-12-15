using Microsoft.Extensions.Options;

namespace Credible.Server.Authentication.Federation;

/// <summary>
/// The issuers of CI id tokens that federated credentials may trust (<see cref="AuthenticationOptions.FederatedIssuers"/>).
/// </summary>
public sealed class FederatedIssuerPolicy
{
    private readonly IOptionsMonitor<AuthenticationOptions> _options;

    public FederatedIssuerPolicy(IOptionsMonitor<AuthenticationOptions> options)
    {
        _options = options;
    }

    /// <summary>
    /// The allowed issuers by name, without the disabled ones (empty values).
    /// </summary>
    public IReadOnlyDictionary<string, string> Issuers =>
        _options
            .CurrentValue.FederatedIssuers.Where(p => !string.IsNullOrWhiteSpace(p.Value))
            .ToDictionary(p => p.Key, p => p.Value.Trim(), StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether an issuer is a plain https URL (no user info, query or fragment, already in its normal form) that
    /// matches one of the <see cref="Issuers"/>.
    /// </summary>
    /// <param name="issuer">The issuer.</param>
    public bool IsAllowed(string? issuer)
    {
        if (
            string.IsNullOrEmpty(issuer)
            || issuer.Contains(FederationPatterns.Wildcard)
            || !Uri.TryCreate(issuer, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0
            || uri.Query.Length > 0
            || uri.Fragment.Length > 0
            // e.g. a host in another case, a default port or dot segments: the discovery URL is built from the text
            || !string.Equals(uri.AbsoluteUri.TrimEnd('/'), issuer.TrimEnd('/'), StringComparison.Ordinal)
        )
        {
            return false;
        }

        return Issuers.Values.Any(pattern => FederationPatterns.MatchesIssuer(pattern, issuer));
    }
}
