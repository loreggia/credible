using Credible.CLI.Login;

namespace Credible.CLI.Tests.Login;

public class PkceTests
{
    [Test]
    public async Task Challenge_IsTheBase64UrlSha256OfTheVerifier()
    {
        // RFC 7636, appendix B
        await Assert
            .That(Pkce.GetChallenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"))
            .IsEqualTo("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM");
    }

    [Test]
    public async Task Create_MakesARandomVerifier_OfAValidLength()
    {
        var first = Pkce.Create();
        var second = Pkce.Create();

        await Assert.That(first.Verifier).IsNotEqualTo(second.Verifier);
        // 43 to 128 unreserved characters
        await Assert.That(first.Verifier.Length).IsBetween(43, 128);
        await Assert.That(first.Verifier.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')).IsTrue();
        await Assert.That(first.Challenge).IsEqualTo(Pkce.GetChallenge(first.Verifier));
    }
}
