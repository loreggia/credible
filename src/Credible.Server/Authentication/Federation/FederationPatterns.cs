using System.Text.RegularExpressions;

namespace Credible.Server.Authentication.Federation;

/// <summary>
/// The wildcards of federated credentials and allowed issuers. Matching is exact and case-sensitive apart from the
/// wildcard.
/// </summary>
public static class FederationPatterns
{
    /// <summary>
    /// The wildcard character.
    /// </summary>
    public const char Wildcard = '*';

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Whether a value matches a pattern in which <c>*</c> stands for any text, including none.
    /// </summary>
    /// <param name="pattern">The pattern, e.g. <c>repo:org/repo:ref:refs/heads/*</c>.</param>
    /// <param name="value">The value.</param>
    public static bool Matches(string pattern, string value)
    {
        return Matches(pattern, value, ".*");
    }

    /// <summary>
    /// Whether an issuer matches an allowed issuer in which <c>*</c> stands for one path segment (one or more characters
    /// other than <c>/</c>, <c>?</c>, <c>#</c> and <c>@</c>), e.g. Azure DevOps's organization ID.
    /// </summary>
    /// <param name="pattern">The allowed issuer, e.g. <c>https://vstoken.dev.azure.com/*</c>.</param>
    /// <param name="issuer">The issuer.</param>
    public static bool MatchesIssuer(string pattern, string issuer)
    {
        return Matches(pattern, issuer, "[^/?#@]+");
    }

    private static bool Matches(string pattern, string value, string wildcard)
    {
        if (!pattern.Contains(Wildcard))
        {
            return string.Equals(pattern, value, StringComparison.Ordinal);
        }

        var regex = "^" + string.Join(wildcard, pattern.Split(Wildcard).Select(Regex.Escape)) + "$";
        try
        {
            return Regex.IsMatch(value, regex, RegexOptions.CultureInvariant | RegexOptions.Singleline, MatchTimeout);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
