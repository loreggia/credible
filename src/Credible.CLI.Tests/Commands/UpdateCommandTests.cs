using System.Text;
using Credible.CLI.Update;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// <c>update</c>: checks for and installs a release of the CLI from the releases (a fake of GitHub's).
/// </summary>
public sealed class UpdateCommandTests : IDisposable
{
    private readonly CliTestHost _host = new();

    public UpdateCommandTests()
    {
        _host.Installation.ExecutablePath = _host.PathIn(OperatingSystem.IsWindows() ? "credible.exe" : "credible");
        File.WriteAllText(_host.Installation.ExecutablePath, "1.0.0");
    }

    private string Executable => File.ReadAllText(_host.Installation.ExecutablePath!);

    public void Dispose() => _host.Dispose();

    [Test]
    public async Task Check_WhenUpToDate_Succeeds()
    {
        _host.Releases.AddRelease("1.0.0", "1.0.0");

        var result = await _host.RunAsync("update", "--check");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(_host.Logs.Entries.Select(e => e.Message)).Contains(m => m.Contains("up to date"));
    }

    [Test]
    public async Task Check_WhenANewerReleaseExists_ReturnsUpdateAvailable_AndChangesNothing()
    {
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update", "--check");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateAvailable);
        await Assert.That(_host.Logs.Entries.Select(e => e.Message)).Contains(m => m.Contains("1.1.0 is available"));
        await Assert.That(Executable).IsEqualTo("1.0.0");
    }

    [Test]
    public async Task Check_InCi_Runs()
    {
        _host.Environment.Variables["CI"] = "true";
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update", "--check");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateAvailable);
    }

    [Test]
    public async Task Check_WhenTheReleasesCantBeReached_FailsToConnect()
    {
        _host.Releases.Error = new HttpRequestException("No such host is known.");

        var result = await _host.RunAsync("update", "--check");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("Could not reach https://github.com/"));
    }

    [Test]
    public async Task Check_FromAMirror_UsesItsUrl()
    {
        _host.Environment.Variables[ReleaseSource.Variable] = "https://mirror.test/credible/";
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        await _host.RunAsync("update", "--check");

        await Assert.That(_host.Releases.Requests.First().ToString()).IsEqualTo("https://mirror.test/credible/latest");
    }

    [Test]
    public async Task Check_WhenTheReleasesMoved_FollowsTheRedirects()
    {
        _host.Releases.MovedFrom = "https://github.com/someone/old-credible/releases";
        _host.Environment.Variables[ReleaseSource.Variable] = _host.Releases.MovedFrom;
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update", "--check");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateAvailable);
    }

    [Test]
    public async Task Update_FromAMirrorWithoutATagRedirect_UsesTheRedirectOfTheLatestDownload()
    {
        _host.Releases.LatestRedirectsToTag = false;
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("1.1.0");
    }

    [Test]
    public async Task Update_FromAStaticMirror_NeedsTheVersion()
    {
        _host.Releases.LatestRedirectsToTag = false;
        _host.Releases.StaticLatestDownloads = true;
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("--version"));

        result = await _host.RunAsync("update", "--version", "1.1.0");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("1.1.0");
    }

    [Test]
    public async Task Update_WhenTheConnectionBreaksDuringTheDownload_FailsToConnect()
    {
        _host.Releases.AddRelease("1.1.0", "1.1.0");
        _host.Releases.BreakDownloads = true;

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.ConnectionFailed);
        await Assert.That(Executable).IsEqualTo("1.0.0");
    }

    [Test]
    public async Task Update_WhenTheExecutableCantBeReplaced_FailsBeforeDownloading()
    {
        _host.Installation.ExecutablePath = _host.PathIn(Path.Combine("missing", "credible"));
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("install script"));
        await Assert.That(_host.Releases.Requests).DoesNotContain(u => u.AbsolutePath.Contains("/v1.1.0/"));
    }

    [Test]
    public async Task Update_InTheContainerImage_WhenItCantReplaceTheCli_SaysToPullANewerTag()
    {
        _host.Environment.Variables[UpdateEnvironment.ContainerVariable] = "true";
        _host.Installation.ExecutablePath = _host.PathIn(Path.Combine("missing", "credible"));
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("pull a newer tag"));
        await Assert.That(_host.Releases.Requests).DoesNotContain(u => u.AbsolutePath.Contains("/v1.1.0/"));
    }

    [Test]
    public async Task Update_InstallsTheLatestRelease()
    {
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("1.1.0");
        await Assert
            .That(_host.Logs.Entries.Select(e => e.Message))
            .Contains(m => m.Contains("Updated credible 1.0.0 to 1.1.0"));
    }

    [Test]
    public async Task Update_InCi_Installs()
    {
        _host.Environment.Variables["TF_BUILD"] = "True";
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("1.1.0");
    }

    [Test]
    public async Task Update_InTheContainerImage_Installs_WithANote()
    {
        _host.Environment.Variables[UpdateEnvironment.ContainerVariable] = "true";
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("1.1.0");
        await Assert
            .That(_host.Logs.Entries)
            .Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("loreggia/credible-cli"));
    }

    [Test]
    public async Task Update_WhenUpToDate_DownloadsNothing()
    {
        _host.Releases.AddRelease("1.0.0", "other");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("1.0.0");
        await Assert.That(_host.Releases.Requests.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Update_OfAPreview_InstallsItsRelease()
    {
        _host.Installation.Version = FakeInstallation.Parse("1.1.0-preview.0.3");
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("1.1.0");
    }

    [Test]
    public async Task Update_WithAVersion_InstallsIt_AlsoAnOlderOne()
    {
        _host.Releases.AddRelease("0.9.0", "0.9.0", latest: false);
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update", "--version", "0.9.0");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.Success);
        await Assert.That(Executable).IsEqualTo("0.9.0");
    }

    [Test]
    public async Task Update_WithAVersionThatDoesNotExist_Fails()
    {
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update", "--version", "9.9.9");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(Executable).IsEqualTo("1.0.0");
    }

    [Test]
    public async Task Update_WithAnInvalidVersion_IsAnInvalidArgument()
    {
        var result = await _host.RunAsync("update", "--version", "latest");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task Update_WithCheckAndVersion_IsAnInvalidArgument()
    {
        var result = await _host.RunAsync("update", "--check", "--version", "1.1.0");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    public async Task Update_WhenTheChecksumDoesNotMatch_ChangesNothing()
    {
        _host.Releases.AddRelease("1.1.0", "1.1.0");
        var archiveName = ReleaseArchive.GetFileName("linux-x64");
        _host.Releases.Releases["1.1.0"][archiveName] = FakeReleaseServer.CreateArchive(
            "linux-x64",
            Encoding.UTF8.GetBytes("tampered")
        );

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("doesn't match"));
        await Assert.That(Executable).IsEqualTo("1.0.0");
    }

    [Test]
    public async Task Update_WithoutItsOwnExecutable_FailsWithAHint()
    {
        _host.Installation.ExecutablePath = null;
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("install script"));
    }

    [Test]
    public async Task Update_OnAPlatformWithoutReleases_FailsWithAHint()
    {
        _host.Installation.RuntimeIdentifier = null;
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("loreggia/credible-cli"));
    }

    [Test]
    public async Task Update_WithoutLatestRelease_Fails()
    {
        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("no release"));
    }

    [Test]
    public async Task Update_DoesNotWriteTheConfigDirectory()
    {
        // under sudo it would be root's, in the user's home
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        await _host.RunAsync("update", "--check");
        await _host.RunAsync("update");

        await Assert.That(Directory.Exists(_host.Environment.Variables["CREDIBLE_CONFIG_DIR"]!)).IsFalse();
    }

    [Test]
    public async Task Update_FromAnHttpUrl_IsRefused()
    {
        _host.Environment.Variables[ReleaseSource.Variable] = "http://mirror.test/releases";
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.InvalidArgument);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("only updates itself over https"));
        await Assert.That(_host.Releases.Requests).IsEmpty();
        await Assert.That(Executable).IsEqualTo("1.0.0");
    }

    [Test]
    public async Task Check_WhenLatestRedirectsInALoop_UsesTheRedirectOfTheLatestDownload()
    {
        _host.Releases.LatestRedirectLoop = true;
        _host.Releases.AddRelease("1.1.0", "1.1.0");

        var result = await _host.RunAsync("update", "--check");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateAvailable);
    }

    [Test]
    public async Task ReleasesClient_DoesNotFollowRedirectsItself()
    {
        // ReleaseSource follows them, refusing https to http and reading the version from them
        var services = new ServiceCollection();
        Program.ConfigureServices(services, new ConfigurationManager());
        using var provider = services.BuildServiceProvider();

        var handler = (HttpMessageHandler?)
            provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ReleaseSource.ClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler;
        }

        await Assert.That(handler).IsTypeOf<SocketsHttpHandler>();
        await Assert.That(((SocketsHttpHandler)handler!).AllowAutoRedirect).IsFalse();
    }

    [Test]
    public async Task Update_DoesNotFollowARedirectFromHttpsToHttp()
    {
        _host.Releases.AddRelease("1.1.0", "1.1.0");
        _host.Releases.DownloadOverHttp = true;

        var result = await _host.RunAsync("update");

        await Assert.That(result).IsEqualTo(Globals.ExitCodes.UpdateFailed);
        await Assert.That(_host.Logs.Errors).Contains(m => m.Contains("from https to http"));
        await Assert.That(Executable).IsEqualTo("1.0.0");
    }
}
