using Credible.Shared.Authentication;
using Credible.Shared.Models.Authentication;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// <c>whoami</c>: the server, the user or client, the profile and the environment.
/// </summary>
public sealed class WhoamiCommandTests : LoginTest
{
    [Test]
    [Arguments("https://credible.test/", "dev")]
    // e.g. a project's credible.json or --server: the profile's environment is one of its own server's
    [Arguments("https://profile.test", "(none: the default values)")]
    public async Task ProfileEnvironment_IsOnlyUsedWithTheProfilesServer(string profileServer, string expected)
    {
        await WriteProfileAsync(profileServer, "dev");
        using var key = ClientKey.Generate();
        Host.Configuration["Credible:Authentication:ClientId"] = "pipeline";
        Host.Configuration["Credible:Authentication:ClientKey"] = key.ExportPrivateKeyPem();
        Host.Api.Identity = new(IdentityType.Client, "pipeline", "Build pipeline", null);

        var result = await Host.RunAsync("whoami", "--server", Server);

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Host.Stdout).Contains($"Environment: {expected}");
    }

    [Test]
    public async Task Whoami_ShowsTheUser_AndTheLogin()
    {
        await Host.RunAsync("login", "--device");

        var result = await Host.RunAsync("whoami");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Host.Stdout).Contains("As:          Jane <jane@example.com> (user)");
        await Assert.That(Host.Stdout).Contains("Method:      credible login");
        await Assert.That(Host.Stdout).Contains("Environment: (none: the default values)");
    }

    [Test]
    public async Task Whoami_WithClientCredentials_ShowsTheClient()
    {
        using var key = ClientKey.Generate();
        Host.Configuration["Credible:Authentication:ClientId"] = "pipeline";
        Host.Configuration["Credible:Authentication:ClientKey"] = key.ExportPrivateKeyPem();
        Host.Api.Identity = new(IdentityType.Client, "pipeline", "Build pipeline", null);

        await Host.RunAsync("whoami");

        await Assert.That(OidcServer.TokenForms.Single()["grant_type"]).IsEqualTo("client_credentials");
        await Assert.That(Host.Stdout).Contains("As:          Build pipeline (pipeline) (client)");
        await Assert.That(Host.Stdout).Contains("Method:      client credentials");
    }

    [Test]
    public async Task Whoami_WithTheFederatedVariable_UsesTheCiToken()
    {
        Host.Configuration["Credible:Authentication:ClientId"] = "pipeline";
        Host.Configuration["CREDIBLE_FEDERATED"] = "gitlab";
        Host.Environment.Variables["CREDIBLE_ID_TOKEN"] = "gitlab-id-token";
        Host.Api.Identity = new(IdentityType.Client, "pipeline", "Build pipeline", null);

        var result = await Host.RunAsync("whoami");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(OidcServer.TokenForms.Single()["client_assertion"]).IsEqualTo("gitlab-id-token");
        await Assert.That(Host.Stdout).Contains("Method:      federated (CI id token)");
    }

    [Test]
    public async Task Whoami_WithTheFederatedOption_UsesTheCiToken()
    {
        Host.Configuration["Credible:Authentication:ClientId"] = "pipeline";
        Host.Environment.Variables["CREDIBLE_ID_TOKEN"] = "gitlab-id-token";
        Host.Api.Identity = new(IdentityType.Client, "pipeline", "Build pipeline", null);

        var result = await Host.RunAsync("whoami", "--federated", "gitlab");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(OidcServer.TokenForms.Single()["client_assertion"]).IsEqualTo("gitlab-id-token");
    }

    [Test]
    public async Task FederatedOption_WithAnUnknownCiSystem_IsAParseError()
    {
        var result = await Host.RunAsync("whoami", "--federated", "jenkins");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(Host.ParseErrors.ToString()).Contains("jenkins");
    }

    [Test]
    public async Task Whoami_WithoutAnyCredentials_SaysHowToSignIn()
    {
        var result = await Host.RunAsync("whoami");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(string.Join("\n", Host.Logs.Errors)).Contains("credible login");
    }
}
