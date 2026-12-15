using Credible.Server.Authentication;
using Credible.Server.Authentication.Federation;
using Microsoft.Extensions.Options;

namespace Credible.Server.Tests.Authentication;

public class FederatedIssuerPolicyTest
{
    [Test]
    [Arguments("https://evil.example.com#.githubusercontent.com")]
    [Arguments("https://evil.example.com?.githubusercontent.com")]
    [Arguments("https://user@token.actions.githubusercontent.com")]
    [Arguments("https://TOKEN.actions.githubusercontent.com")]
    [Arguments("https://token.actions.githubusercontent.com:443")]
    public async Task IssuerPolicy_RefusesIssuersThatArentPlainUrls(string issuer)
    {
        var policy = new FederatedIssuerPolicy(
            new StaticOptionsMonitor(
                new AuthenticationOptions
                {
                    FederatedIssuers = new(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Wildcard"] = "https://*.githubusercontent.com",
                        ["Other"] = "https://*",
                    },
                }
            )
        );

        await Assert.That(policy.IsAllowed(issuer)).IsFalse();
        await Assert.That(policy.IsAllowed("https://token.actions.githubusercontent.com")).IsTrue();
    }

    [Test]
    [Arguments("https://*.example.com", "https://ci.example.com", true)]
    [Arguments("https://*.example.com", "https://evil.com#.example.com", false)]
    [Arguments("https://*.example.com", "https://evil.com?.example.com", false)]
    [Arguments("https://*.example.com", "https://evil.com@ci.example.com", false)]
    [Arguments("https://vstoken.dev.azure.com/*", "https://vstoken.dev.azure.com/org", true)]
    [Arguments("https://vstoken.dev.azure.com/*", "https://vstoken.dev.azure.com/org/extra", false)]
    public async Task IssuerWildcard_MatchesOnePlainSegment(string pattern, string issuer, bool matches)
    {
        await Assert.That(FederationPatterns.MatchesIssuer(pattern, issuer)).IsEqualTo(matches);
    }

    private sealed class StaticOptionsMonitor(AuthenticationOptions value) : IOptionsMonitor<AuthenticationOptions>
    {
        public AuthenticationOptions CurrentValue => value;

        public AuthenticationOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<AuthenticationOptions, string?> listener) => null;
    }
}
