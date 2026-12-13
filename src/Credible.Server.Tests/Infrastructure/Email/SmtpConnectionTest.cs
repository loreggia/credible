using Credible.Server.Infrastructure.Email;

namespace Credible.Server.Tests.Infrastructure.Email;

public class SmtpConnectionTest
{
    [Test]
    public async Task Parse_ReadsTheHostAndPort()
    {
        var connection = SmtpConnection.Parse("Endpoint=smtp://smtp.example.com:587");

        await Assert.That(connection).IsEqualTo(new SmtpConnection("smtp.example.com", 587, null, null));
    }

    [Test]
    public async Task Parse_UsesPort25_IfTheEndpointHasNone()
    {
        var connection = SmtpConnection.Parse("Endpoint=smtp://smtp.example.com");

        await Assert.That(connection.Port).IsEqualTo(25);
    }

    [Test]
    public async Task Parse_ReadsTheUsernameAndPasswordKeys_WithoutDecoding()
    {
        var connection = SmtpConnection.Parse(
            "Endpoint=smtp://smtp.example.com:587;Username=me@example.com;Password=p@ss:w%40rd/?#"
        );

        await Assert
            .That(connection)
            .IsEqualTo(new SmtpConnection("smtp.example.com", 587, "me@example.com", "p@ss:w%40rd/?#"));
    }

    [Test]
    [Arguments("Password=\"p;a=s's\"", "p;a=s's")]
    [Arguments("Password='p;a=s\"s'", "p;a=s\"s")]
    [Arguments("Password=\"p\"\"a;ss\"", "p\"a;ss")]
    [Arguments("Password='p''a;ss'", "p'a;ss")]
    public async Task Parse_ReadsAQuotedPassword(string password, string expected)
    {
        var connection = SmtpConnection.Parse($"Endpoint=smtp://smtp.example.com:587;Username=me;{password}");

        await Assert.That(connection.Password).IsEqualTo(expected);
    }

    [Test]
    public async Task Parse_KeysAreCaseInsensitive()
    {
        var connection = SmtpConnection.Parse("endpoint=smtp://smtp.example.com:587;USERNAME=me;password=secret");

        await Assert.That(connection).IsEqualTo(new SmtpConnection("smtp.example.com", 587, "me", "secret"));
    }

    [Test]
    public async Task Parse_DecodesTheCredentialsInTheEndpoint()
    {
        var connection = SmtpConnection.Parse(
            "Endpoint=smtp://me%40example.com:p%40ss%3Aw%3Bd%25%2F@smtp.example.com:587"
        );

        await Assert
            .That(connection)
            .IsEqualTo(new SmtpConnection("smtp.example.com", 587, "me@example.com", "p@ss:w;d%/"));
    }

    [Test]
    public async Task Parse_SplitsTheEndpointsCredentialsAtTheFirstColon()
    {
        var connection = SmtpConnection.Parse("Endpoint=smtp://user:pa:ss@smtp.example.com:587");

        await Assert.That(connection).IsEqualTo(new SmtpConnection("smtp.example.com", 587, "user", "pa:ss"));
    }

    [Test]
    public async Task Parse_ReadsAUserWithoutPasswordInTheEndpoint()
    {
        var connection = SmtpConnection.Parse("Endpoint=smtp://user@smtp.example.com:587");

        await Assert.That(connection).IsEqualTo(new SmtpConnection("smtp.example.com", 587, "user", null));
    }

    [Test]
    public async Task Parse_TheKeysWinOverTheEndpointsCredentials()
    {
        var connection = SmtpConnection.Parse(
            "Endpoint=smtp://old:old@smtp.example.com:587;Username=new;Password=secret"
        );

        await Assert.That(connection).IsEqualTo(new SmtpConnection("smtp.example.com", 587, "new", "secret"));
    }

    [Test]
    public async Task Parse_AnEmptyUsernameSendsWithoutAuthentication()
    {
        var connection = SmtpConnection.Parse("Endpoint=smtp://smtp.example.com:587;Username=;Password=secret");

        await Assert.That(connection.UserName).IsNull();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("Username=me;Password=secret")]
    [Arguments("Endpoint=smtp.example.com")]
    [Arguments("Endpoint=smtp://me@example.com:p@ss@smtp.example.com:587")]
    [Arguments("Endpoint=smtp://smtp.example.com:587;Password=\"unterminated")]
    public async Task Parse_Throws_IfTheEndpointIsMissingOrInvalid(string? connectionString)
    {
        await Assert
            .That(() => SmtpConnection.Parse(connectionString))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("Smtp connection string");
    }

    [Test]
    public async Task Parse_TheErrorDoesNotContainThePassword()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            SmtpConnection.Parse("Endpoint=smtp://me:p@ss-secret@smtp.example.com:587")
        );

        await Assert.That(exception.Message).DoesNotContain("secret");
    }

    [Test]
    public async Task ToString_DoesNotContainTheCredentials()
    {
        var connection = new SmtpConnection("smtp.example.com", 587, "me", "secret");

        await Assert.That(connection.ToString()).IsEqualTo("smtp.example.com:587");
    }
}
