using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Credible.CLI.Login;

/// <summary>
/// A PKCE pair (RFC 7636, method S256): the verifier stays with the CLI, the challenge goes into the authorization
/// request, so only the CLI that started the sign-in can redeem the code.
/// </summary>
/// <param name="Verifier">The random verifier, sent with the code to the token endpoint.</param>
/// <param name="Challenge">The verifier's SHA-256 hash, base64url-encoded.</param>
public sealed record Pkce(string Verifier, string Challenge)
{
    public const string Method = "S256";

    public static Pkce Create()
    {
        var verifier = RandomValue();
        return new Pkce(verifier, GetChallenge(verifier));
    }

    public static string GetChallenge(string verifier) =>
        Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    /// <summary>
    /// A random base64url value of 32 bytes, e.g. a PKCE verifier or the state of an authorization request.
    /// </summary>
    public static string RandomValue() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
