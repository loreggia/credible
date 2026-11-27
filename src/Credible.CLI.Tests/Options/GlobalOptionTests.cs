using Credible.CLI.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Credible.CLI.Tests.Options;

/// <summary>
/// The global options override the configuration (appsettings.json / environment variables) for every command.
/// </summary>
[NotInParallel(nameof(Commands.CommandTests))]
public class GlobalOptionTests
{
    [Test]
    public async Task Options_OverrideConfiguration()
    {
        using var host = new CliTestHost();

        var exitCode = await host.RunAsync(
            "tc",
            "--server",
            "https://other.test",
            "--client-id",
            "cli-id",
            "--client-secret",
            "cli-secret"
        );

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        var server = host.Services!.GetRequiredService<IOptions<ServerOptions>>().Value;
        var auth = host.Services!.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        await Assert.That(server.Url).IsEqualTo("https://other.test/");
        await Assert.That(auth.ClientId).IsEqualTo("cli-id");
        await Assert.That(auth.ClientSecret).IsEqualTo("cli-secret");
    }

    [Test]
    public async Task WithoutOptions_UsesConfiguration()
    {
        using var host = new CliTestHost();

        await host.RunAsync("tc");

        var server = host.Services!.GetRequiredService<IOptions<ServerOptions>>().Value;
        var auth = host.Services!.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        await Assert.That(server.Url).IsEqualTo("https://credible.test");
        await Assert.That(auth.ClientId).IsEqualTo("client");
    }

    [Test]
    public async Task AspireServiceUrl_OverridesConfiguredUrl()
    {
        using var host = new CliTestHost();
        host.Configuration["services:credible-server:https:0"] = "https://aspire.test:5001";

        await host.RunAsync("tc");

        var server = host.Services!.GetRequiredService<IOptions<ServerOptions>>().Value;
        await Assert.That(server.Url).IsEqualTo("https://aspire.test:5001");
    }

    [Test]
    [Arguments("not-a-uri")]
    [Arguments("relative/path")]
    public async Task Server_InvalidUri_IsInvalidArgument(string server)
    {
        using var host = new CliTestHost();

        var exitCode = await host.RunAsync("tc", "-s", server);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(host.ParseErrors.ToString()).Contains("Must be a valid URI.");
    }

    [Test]
    public async Task Environment_IsNotSetByDefault()
    {
        using var host = new CliTestHost();

        await host.RunAsync("tc");

        await Assert.That(EnvironmentName(host)).IsNull();
    }

    [Test]
    public async Task Environment_OptionOverridesConfigurationAndVariable()
    {
        using var host = new CliTestHost();
        host.Configuration[EnvironmentOptions.Key] = "staging";
        host.Configuration[EnvironmentOptions.Variable] = "development";

        var exitCode = await host.RunAsync("tc", "-e", "production");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(EnvironmentName(host)).IsEqualTo("production");
    }

    [Test]
    public async Task Environment_ConfigurationOverridesVariable()
    {
        using var host = new CliTestHost();
        host.Configuration[EnvironmentOptions.Key] = "staging";
        host.Configuration[EnvironmentOptions.Variable] = "development";

        await host.RunAsync("tc");

        await Assert.That(EnvironmentName(host)).IsEqualTo("staging");
    }

    [Test]
    public async Task Environment_FallsBackToTheVariable()
    {
        using var host = new CliTestHost();
        host.Configuration[EnvironmentOptions.Variable] = "development";

        await host.RunAsync("tc");

        await Assert.That(EnvironmentName(host)).IsEqualTo("development");
    }

    [Test]
    [Arguments("prod/eu")]
    [Arguments("with space")]
    public async Task Environment_InvalidName_IsInvalidArgument(string name)
    {
        using var host = new CliTestHost();

        var exitCode = await host.RunAsync("tc", "--environment", name);

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(host.ParseErrors.ToString()).Contains("Not a valid environment name.");
    }

    private static string? EnvironmentName(CliTestHost host) =>
        host.Services!.GetRequiredService<IOptions<EnvironmentOptions>>().Value.Name;

    [Test]
    public async Task Verbose_LowersTheDefaultLogLevel()
    {
        using var host = new CliTestHost();

        await host.RunAsync("tc", "-v");

        var configuration = host.Services!.GetRequiredService<IConfiguration>();
        await Assert.That(configuration["Logging:LogLevel:Default"]).IsEqualTo("Information");
    }

    [Test]
    public async Task Options_WorkAfterTheSubcommand()
    {
        using var host = new CliTestHost();
        host.Api.AddSecret("Folder/Secret", "value");

        var exitCode = await host.RunAsync("secret", "get", "--secret", "Folder/Secret", "-s", "https://other.test");

        await Assert.That(exitCode).IsEqualTo(Globals.ExitCodes.Success);
        var server = host.Services!.GetRequiredService<IOptions<ServerOptions>>().Value;
        await Assert.That(server.Url).IsEqualTo("https://other.test/");
    }
}
