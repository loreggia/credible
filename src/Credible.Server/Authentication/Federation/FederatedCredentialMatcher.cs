using Credible.Server.DataAccess.Entities;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Credible.Server.Authentication.Federation;

/// <summary>
/// Whether a validated CI id token matches a federated credential: the same issuer, the credential's audience among the
/// token's, and the subject and every claim condition matched (<see cref="FederationPatterns.Matches(string, string)"/>; a claim with
/// several values matches when one of them does).
/// </summary>
public static class FederatedCredentialMatcher
{
    /// <summary>
    /// Whether the token matches the credential.
    /// </summary>
    /// <param name="credential">The credential.</param>
    /// <param name="token">The token, already validated.</param>
    public static bool Matches(FederatedCredentialEntity credential, JsonWebToken token)
    {
        if (!string.Equals(credential.Issuer, token.Issuer, StringComparison.Ordinal))
        {
            return false;
        }

        if (!token.Audiences.Contains(credential.Audience, StringComparer.Ordinal))
        {
            return false;
        }

        if (credential.Subject != null && !FederationPatterns.Matches(credential.Subject, token.Subject ?? ""))
        {
            return false;
        }

        // a credential without a subject must have conditions (the validators require one or the other)
        if (credential.Subject == null && credential.ClaimConditions.Count == 0)
        {
            return false;
        }

        return credential.ClaimConditions.All(condition =>
            GetClaimValues(token, condition.Key).Any(value => FederationPatterns.Matches(condition.Value, value))
        );
    }

    // an array claim is one claim per element
    private static IEnumerable<string> GetClaimValues(JsonWebToken token, string claimType)
    {
        return token.Claims.Where(c => string.Equals(c.Type, claimType, StringComparison.Ordinal)).Select(c => c.Value);
    }
}
