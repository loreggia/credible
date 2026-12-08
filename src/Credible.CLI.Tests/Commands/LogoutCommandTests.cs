using System.Net;
using Credible.Shared;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// <c>logout</c>: the login is revoked on the server and deleted here.
/// </summary>
public sealed class LogoutCommandTests : LoginTest
{
    [Test]
    public async Task Logout_RevokesTheRefreshToken_AndDeletesTheLogin()
    {
        await Host.RunAsync("login", "--device");

        var result = await Host.RunAsync("logout");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(OidcServer.RevokeForm!["token"]).IsEqualTo("refresh-token");
        await Assert.That(OidcServer.RevokeForm["token_type_hint"]).IsEqualTo("refresh_token");
        await Assert.That(OidcServer.RevokeForm["client_id"]).IsEqualTo(SharedGlobals.CliClientId);
        await Assert.That(Host.Credentials.Logins).IsEmpty();
    }

    [Test]
    public async Task Logout_WhenTheServerRefuses_StillDeletesTheLogin()
    {
        await Host.RunAsync("login", "--device");
        OidcServer.RevokeStatus = HttpStatusCode.BadRequest;

        var result = await Host.RunAsync("logout");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert.That(Host.Credentials.Logins).IsEmpty();
    }

    [Test]
    public async Task Logout_WithoutALogin_Succeeds()
    {
        var result = await Host.RunAsync("logout");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(OidcServer.RevokeForm).IsNull();
    }
}
