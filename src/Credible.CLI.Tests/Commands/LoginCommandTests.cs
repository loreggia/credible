using System.Net;
using Credible.CLI.Login;
using Credible.Shared;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// <c>login</c>: the browser and device flows, the stored login and the profile.
/// </summary>
public sealed class LoginCommandTests : LoginTest
{
    [Test]
    public async Task Device_ShowsTheCode_PollsUntilApproved_AndStoresTheLogin()
    {
        var result = await Host.RunAsync("login", "--device");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Messages).Contains("ABCD-EFGH");
        await Assert.That(Messages).Contains($"{Server}/connect/verify");
        await Assert.That(Messages).Contains("Signed in to https://credible.test as Jane <jane@example.com>");
        // two pending answers, then the tokens
        await Assert.That(OidcServer.TokenForms.Count(f => f["grant_type"] == StubOidcServer.DeviceGrant)).IsEqualTo(3);
        await Assert.That(OidcServer.DeviceForm!["client_id"]).IsEqualTo(SharedGlobals.CliClientId);
        await Assert.That(OidcServer.DeviceForm["scope"]).IsEqualTo("api offline_access");

        var login = Host.Credentials.Get(Server)!;
        await Assert.That(login.RefreshToken).IsEqualTo("refresh-token");
        await Assert.That(login.AccessToken).IsEqualTo("access-token");
        await Assert.That(Host.Browser.Opened).IsEmpty();
    }

    [Test]
    public async Task WithoutABrowser_UsesTheDeviceFlow()
    {
        Host.Browser.IsAvailable = false;

        var result = await Host.RunAsync("login");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(OidcServer.TokenForms.Last()["grant_type"]).IsEqualTo(StubOidcServer.DeviceGrant);
    }

    [Test]
    public async Task Device_PollThatCantConnect_IsRetried()
    {
        var failed = false;
        OidcServer.OnRequest = path =>
        {
            if (path == "/connect/token" && !failed)
            {
                failed = true;
                throw new HttpRequestException("The connection was reset.");
            }
        };

        var result = await Host.RunAsync("login", "--device");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Host.Credentials.Get(Server)!.RefreshToken).IsEqualTo("refresh-token");
    }

    [Test]
    public async Task Device_WithoutAConnection_IsConnectionFailed()
    {
        OidcServer.OnRequest = path =>
        {
            if (path == "/connect/device")
            {
                throw new HttpRequestException("The connection was reset.");
            }
        };

        var result = await Host.RunAsync("login", "--device");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
    }

    [Test]
    public async Task Device_TokenRefused_IsAuthenticationFailedWithTheServersDescription()
    {
        OidcServer.TokenStatus = HttpStatusCode.BadRequest;
        OidcServer.TokenResponse =
            """{"error":"invalid_grant","error_description":"The user may no longer sign in."}""";

        var result = await Host.RunAsync("login", "--device");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert.That(string.Join("\n", Host.Logs.Errors)).Contains("The user may no longer sign in.");
        await Assert.That(Host.Credentials.Logins).IsEmpty();
    }

    [Test]
    public async Task Device_Denied_IsAuthenticationFailed()
    {
        OidcServer.DeviceAnswer = "access_denied";

        var result = await Host.RunAsync("login", "--device");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert.That(Host.Logs.Errors).Contains("The sign-in was denied.");
        await Assert.That(Host.Credentials.Logins).IsEmpty();
    }

    [Test]
    public async Task Browser_SignsInWithPkce_ThroughTheLoopbackRedirect()
    {
        Host.Browser.IsAvailable = true;
        Task? redirect = null;
        Host.Browser.OnOpen = url => redirect = FollowRedirectAsync(url);

        var result = await Host.RunAsync("login");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await redirect!;
        var authorize = LoopbackListener.ParseQuery(new Uri(Host.Browser.Opened.Single()).Query.TrimStart('?'));
        await Assert.That(authorize["client_id"]).IsEqualTo(SharedGlobals.CliClientId);
        await Assert.That(authorize["response_type"]).IsEqualTo("code");
        await Assert.That(authorize["code_challenge_method"]).IsEqualTo("S256");
        await Assert.That(authorize["redirect_uri"]).StartsWith("http://127.0.0.1:");

        var token = OidcServer.TokenForms.Single();
        await Assert.That(token["grant_type"]).IsEqualTo("authorization_code");
        await Assert.That(token["code"]).IsEqualTo("the-code");
        await Assert.That(token["redirect_uri"]).IsEqualTo(authorize["redirect_uri"]);
        await Assert.That(Pkce.GetChallenge(token["code_verifier"])).IsEqualTo(authorize["code_challenge"]);
        await Assert.That(Host.Credentials.Get(Server)!.RefreshToken).IsEqualTo("refresh-token");
    }

    [Test]
    public async Task NoBrowser_ShowsTheUrl_WithoutOpeningTheBrowser()
    {
        Host.Browser.IsAvailable = true;
        var login = Host.RunAsync("login", "--no-browser");

        // the URL in the log, on a line of its own
        string? url = null;
        for (var i = 0; i < 100 && url == null; i++)
        {
            url = Host
                .Logs.Entries.Select(e => e.Message.Split(Environment.NewLine).Last().Trim())
                .FirstOrDefault(m => m.StartsWith($"{Server}/connect/authorize?"));
            await Task.Delay(50);
        }

        await FollowRedirectAsync(url!);
        await Assert.That(await login).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Host.Browser.Opened).IsEmpty();
        await Assert.That(OidcServer.TokenForms.Single()["grant_type"]).IsEqualTo("authorization_code");
    }

    [Test]
    public async Task Login_WithAServer_MakesItTheProfiles_AndKeepsTheEnvironment()
    {
        Host.Configuration.Remove("Credible:Server:Url");

        var result = await Host.RunAsync(
            "login",
            "--device",
            "--server",
            Server,
            "--environment",
            "dev",
            "--profile",
            "work"
        );

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        var profile = await File.ReadAllTextAsync(
            Path.Combine(ConfigDirectory.Get(Host.Environment), UserConfig.FileName)
        );
        await Assert.That(profile).Contains("\"work\"");
        await Assert.That(profile).Contains("\"server\": \"https://credible.test/\"");
        await Assert.That(profile).Contains("\"environment\": \"dev\"");

        // the following commands use the profile's server and environment
        Host.Environment.Variables[ProfileProvider.Variable] = "work";
        await Host.RunAsync("whoami");
        await Assert.That(Host.Stdout).Contains("Server:      https://credible.test/");
        await Assert.That(Host.Stdout).Contains("Profile:     work");
        await Assert.That(Host.Stdout).Contains("Environment: dev");
    }

    [Test]
    public async Task Login_WithAnotherServer_RemovesTheProfilesEnvironment()
    {
        // the environment was one of the profile's previous server
        await WriteProfileAsync("https://previous.test", "prod");
        Host.Configuration.Remove("Credible:Server:Url");

        var result = await Host.RunAsync("login", "--device", "--server", Server);

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        var profile = await ReadProfileAsync();
        await Assert.That(profile).Contains("\"server\": \"https://credible.test/\"");
        await Assert.That(profile).DoesNotContain("prod");
    }

    [Test]
    public async Task Login_ToAServerThatIsntTheProfiles_DoesntStoreTheEnvironment()
    {
        // e.g. the server of a project's credible.json
        await WriteProfileAsync("https://profile.test", "prod");

        var result = await Host.RunAsync("login", "--device", "--environment", "dev");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        var profile = await ReadProfileAsync();
        await Assert.That(profile).Contains("\"server\": \"https://profile.test\"");
        await Assert.That(profile).Contains("\"environment\": \"prod\"");
    }

    [Test]
    public async Task Login_Again_RevokesThePreviousLogin()
    {
        await Host.RunAsync("login", "--device");
        OidcServer.RefreshToken = "second-refresh-token";

        var result = await Host.RunAsync("login", "--device");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(OidcServer.RevokeForm!["token"]).IsEqualTo("refresh-token");
        await Assert.That(Host.Credentials.Get(Server)!.RefreshToken).IsEqualTo("second-refresh-token");
    }

    [Test]
    public async Task Login_Again_WhenThePreviousCantBeRevoked_StillSucceeds()
    {
        await Host.RunAsync("login", "--device");
        OidcServer.RefreshToken = "second-refresh-token";
        OidcServer.RevokeStatus = HttpStatusCode.BadRequest;

        var result = await Host.RunAsync("login", "--device");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Host.Credentials.Get(Server)!.RefreshToken).IsEqualTo("second-refresh-token");
    }

    /// <summary>
    /// What the server does after the user signed in: redirects the browser to the CLI's listener.
    /// </summary>
    private static async Task FollowRedirectAsync(string authorizeUrl)
    {
        var query = LoopbackListener.ParseQuery(new Uri(authorizeUrl).Query.TrimStart('?'));
        using var http = new HttpClient();
        var response = await http.GetAsync(
            $"{query["redirect_uri"]}?code=the-code&state={Uri.EscapeDataString(query["state"])}"
        );
        response.EnsureSuccessStatusCode();
    }
}
