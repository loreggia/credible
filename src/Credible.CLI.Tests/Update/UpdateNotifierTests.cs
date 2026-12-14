using System.CommandLine;
using System.Text.Json;
using Credible.CLI.Login;
using Credible.CLI.Update;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Credible.CLI.Tests.Update;

/// <summary>
/// The hint after a command that a newer release of the CLI exists.
/// </summary>
public sealed class UpdateNotifierTests : IDisposable
{
    private readonly CliTestHost _host = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    public UpdateNotifierTests()
    {
        // a user's terminal
        _host.Environment.IsErrorRedirected = false;
        _host.Installation.ExecutablePath = _host.PathIn("credible");
        _host.TimeProvider = _time;
        _host.Releases.AddRelease("1.1.0", "1.1.0");
    }

    private string ConfigDirectory => _host.Environment.Variables["CREDIBLE_CONFIG_DIR"]!;

    private bool HintShown =>
        _host.Logs.Entries.Any(e => e.Message.Contains("1.1.0 is available") && e.Message.Contains("credible update"));

    public void Dispose() => _host.Dispose();

    [Test]
    public async Task Hint_WhenANewerReleaseExists_IsShownAfterTheCommand()
    {
        var result = await _host.RunAsync("test-connection");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(HintShown).IsTrue();
    }

    [Test]
    public async Task Hint_WhenUpToDate_IsNotShown()
    {
        _host.Installation.Version = FakeInstallation.Parse("1.1.0");

        await _host.RunAsync("test-connection");

        await Assert.That(_host.Logs.Entries).DoesNotContain(e => e.Message.Contains("is available"));
    }

    [Test]
    public async Task Hint_LooksAtMostOnceADay()
    {
        await _host.RunAsync("test-connection");
        _time.Advance(TimeSpan.FromHours(23));
        await _host.RunAsync("test-connection");

        await Assert.That(_host.Releases.Requests.Count).IsEqualTo(1);
        // the second command shows the release the first one found
        await Assert.That(_host.Logs.Entries.Count(e => e.Message.Contains("1.1.0 is available"))).IsEqualTo(2);

        _time.Advance(TimeSpan.FromHours(1));
        await _host.RunAsync("test-connection");

        await Assert.That(_host.Releases.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Hint_WhenTheLookupFails_DoesNotFailTheCommand_OrLookAgainThatDay()
    {
        _host.Releases.Error = new HttpRequestException("No such host is known.");

        var result = await _host.RunAsync("test-connection");
        await _host.RunAsync("test-connection");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Logs.Errors).IsEmpty();
        await Assert.That(_host.Releases.Requests.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Hint_WhenTheLookupIsSlow_DoesNotHoldTheCommandUp()
    {
        _host.Releases.Delay = TimeSpan.FromSeconds(30);
        var started = DateTime.UtcNow;

        var result = await _host.RunAsync("test-connection");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        // the 0.5 s it waits after the command, not the lookup's 5 s timeout
        await Assert.That(DateTime.UtcNow - started).IsLessThan(TimeSpan.FromSeconds(2));
        await Assert.That(HintShown).IsFalse();
    }

    [Test]
    [Arguments("CI", "true")]
    [Arguments("GITHUB_ACTIONS", "true")]
    [Arguments("TF_BUILD", "True")]
    [Arguments("CREDIBLE_CLI_CONTAINER", "true")]
    [Arguments("CREDIBLE_NO_UPDATE_CHECK", "1")]
    public async Task Hint_IsOff_InCi_InTheImage_AndWhenTurnedOff(string variable, string value)
    {
        _host.Environment.Variables[variable] = value;

        await _host.RunAsync("test-connection");

        await Assert.That(HintShown).IsFalse();
        await Assert.That(_host.Releases.Requests).IsEmpty();
    }

    [Test]
    public async Task Hint_IsOn_WhenTheVariableIsFalse()
    {
        _host.Environment.Variables["CI"] = "false";

        await _host.RunAsync("test-connection");

        await Assert.That(HintShown).IsTrue();
    }

    [Test]
    public async Task Hint_IsOff_WhenStderrIsRedirected()
    {
        _host.Environment.IsErrorRedirected = true;

        await _host.RunAsync("test-connection");

        await Assert.That(_host.Releases.Requests).IsEmpty();
    }

    [Test]
    public async Task Hint_IsOff_InTheConfig()
    {
        Directory.CreateDirectory(ConfigDirectory);
        await File.WriteAllTextAsync(Path.Combine(ConfigDirectory, "config.json"), """{ "updateCheck": false }""");

        await _host.RunAsync("test-connection");

        await Assert.That(_host.Releases.Requests).IsEmpty();
    }

    [Test]
    public async Task Hint_IsOff_WithoutItsOwnExecutable()
    {
        _host.Installation.ExecutablePath = null;

        await _host.RunAsync("test-connection");

        await Assert.That(_host.Releases.Requests).IsEmpty();
    }

    [Test]
    public async Task Hint_IsNotShownByUpdate()
    {
        await _host.RunAsync("update", "--check");

        await Assert.That(_host.Logs.Entries.Count(e => e.Message.Contains("1.1.0 is available"))).IsEqualTo(1);
    }

    [Test]
    public async Task Login_KeepsTheConfigSetting()
    {
        Directory.CreateDirectory(ConfigDirectory);
        var path = Path.Combine(ConfigDirectory, "config.json");
        await File.WriteAllTextAsync(path, """{ "updateCheck": false }""");

        await _host.RunAsync("test-connection");
        var profiles = _host.Services!.GetRequiredService<IProfileProvider>();
        await profiles.SaveAsync(new UserProfile { Server = "https://credible.test" }, CancellationToken.None);

        using var config = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        await Assert.That(config.RootElement.GetProperty("updateCheck").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Hint_WhenTheClockWasSetBack_LooksAgain()
    {
        // a check "in 3 days": the clock was ahead then
        Directory.CreateDirectory(ConfigDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(ConfigDirectory, UpdateCheckState.FileName),
            $$"""{ "checkedAt": "{{_time.GetUtcNow().AddDays(3):O}}", "latestVersion": "1.0.0" }"""
        );

        await _host.RunAsync("test-connection");

        await Assert.That(_host.Releases.Requests.Count).IsEqualTo(1);
        await Assert.That(HintShown).IsTrue();
    }

    [Test]
    public async Task Run_KeepsTheExitCodeOfItsCommand()
    {
        _host.Api.AddSecret("App/ApiKey", "key");
        _host.Processes.ExitCode = 42;

        var result = await _host.RunAsync("run", "--env", "KEY=App/ApiKey", "--", "dotnet", "--info");

        await Assert.That(result).IsEqualTo(42);
        await Assert.That(HintShown).IsTrue();
    }

    [Test]
    public async Task Command_ThatThrows_RunsOnce_AndTheExceptionPasses()
    {
        var notifier = await GetNotifierAsync();
        var runs = 0;

        await Assert.ThrowsAsync<InvalidOperationException>(() => notifier.RunAsync(new Command("test"), () =>
            {
                runs++;
                throw new InvalidOperationException("failed");
            }));

        await Assert.That(runs).IsEqualTo(1);
    }

    [Test]
    [Arguments(130)]
    // a command of `run` that Ctrl+C ended on Windows (STATUS_CONTROL_C_EXIT)
    [Arguments(unchecked((int)0xC000013A))]
    public async Task Command_CancelledWithCtrlC_GetsNoHint(int exitCode)
    {
        var notifier = await GetNotifierAsync();

        var result = await notifier.RunAsync(new Command("test"), () => Task.FromResult(exitCode));

        await Assert.That(result).IsEqualTo(exitCode);
        await Assert.That(HintShown).IsFalse();
    }

    [Test]
    public async Task Command_WithAnInvalidConfigDirectory_StillRuns()
    {
        var notifier = await GetNotifierAsync();
        _host.Environment.Variables["CREDIBLE_CONFIG_DIR"] = "invalid\0directory";
        var runs = 0;

        var result = await notifier.RunAsync(new Command("test"), () =>
        {
            runs++;
            return Task.FromResult(0);
        });

        await Assert.That(result).IsEqualTo(0);
        await Assert.That(runs).IsEqualTo(1);
    }

    /// <summary>
    /// The notifier of the CLI's services, for commands that can't be run through the command line.
    /// </summary>
    private async Task<UpdateNotifier> GetNotifierAsync()
    {
        // turned off for the run that builds the services
        _host.Environment.IsErrorRedirected = true;
        await _host.RunAsync("test-connection");
        _host.Environment.IsErrorRedirected = false;
        _host.Logs.Clear();
        return _host.Services!.GetRequiredService<UpdateNotifier>();
    }
}
