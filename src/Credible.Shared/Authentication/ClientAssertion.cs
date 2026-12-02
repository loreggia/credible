using System.Runtime.Versioning;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Credible.Shared.Authentication;

/// <summary>
/// Builds the client assertion a client authenticates with at the token endpoint (<c>private_key_jwt</c>, RFC 7523): a
/// short-lived JWT signed with the client's private key.
/// </summary>
[UnsupportedOSPlatform("browser")]
public static class ClientAssertion
{
    /// <summary>
    /// The assertion's JWT type (<c>typ</c>), as defined by the update of RFC 7523 and required by OpenIddict 7.
    /// </summary>
    public const string TokenType = "client-authentication+jwt";

    /// <summary>
    /// The value of the <c>client_assertion_type</c> parameter.
    /// </summary>
    public const string AssertionType = "urn:ietf:params:oauth:client-assertion-type:jwt-bearer";

    /// <summary>
    /// How long an assertion is valid by default.
    /// </summary>
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(2);

    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    /// <summary>
    /// Creates a signed client assertion.
    /// </summary>
    /// <param name="key">The client's key, with its private key.</param>
    /// <param name="clientId">The client ID, the assertion's issuer and subject.</param>
    /// <param name="audience">The authorization server's issuer URI.</param>
    /// <param name="now">The current time.</param>
    /// <param name="lifetime">How long the assertion is valid; <see cref="DefaultLifetime"/> when null.</param>
    /// <returns>The assertion as a compact JWS.</returns>
    /// <exception cref="InvalidOperationException">The key has no private key.</exception>
    public static string Create(
        ClientKey key,
        string clientId,
        string audience,
        DateTimeOffset now,
        TimeSpan? lifetime = null
    )
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrEmpty(clientId);
        ArgumentException.ThrowIfNullOrEmpty(audience);

        return Handler.CreateToken(
            new SecurityTokenDescriptor
            {
                TokenType = TokenType,
                Issuer = clientId,
                Audience = audience,
                IssuedAt = now.UtcDateTime,
                Expires = now.Add(lifetime ?? DefaultLifetime).UtcDateTime,
                Claims = new Dictionary<string, object>
                {
                    [JwtRegisteredClaimNames.Sub] = clientId,
                    [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
                },
                SigningCredentials = key.CreateSigningCredentials(),
            }
        );
    }
}
