using System.Text;
using Credible.CLI.Infrastructure;
using Credible.CLI.Login;
using Microsoft.Extensions.Configuration;

namespace Credible.CLI.Tests.Login;

/// <summary>
/// The files in the CLI configuration directory: the profiles and the stored logins.
/// </summary>
public sealed class StoreTests : IDisposable
{
    private readonly CliTestHost.FakeEnvironment _environment;

    public StoreTests()
    {
        _environment = new CliTestHost.FakeEnvironment(
            Directory.CreateTempSubdirectory("credible-store-tests").FullName
        );
        _environment.Variables[ConfigDirectory.Variable] = "config";
    }

    private string ConfigPath(string fileName) => Path.Combine(_environment.CurrentDirectory, "config", fileName);

    public void Dispose() => Directory.Delete(_environment.CurrentDirectory, recursive: true);

    [Test]
    public async Task Credentials_RoundTrip_PerServer()
    {
        var store = new CredentialStore(_environment);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1);

        await store.SetAsync(
            "https://credible.example.com/",
            new StoredLogin
            {
                RefreshToken = "refresh-1",
                AccessToken = "access-1",
                AccessTokenExpiresAt = expiresAt,
            },
            CancellationToken.None
        );
        await store.SetAsync(
            "https://other.example.com",
            new StoredLogin { RefreshToken = "refresh-2" },
            CancellationToken.None
        );

        // a new instance reads the file
        var read = new CredentialStore(_environment);
        var login = read.Get("https://credible.example.com");
        await Assert.That(login!.RefreshToken).IsEqualTo("refresh-1");
        await Assert.That(login.AccessToken).IsEqualTo("access-1");
        await Assert.That(login.AccessTokenExpiresAt).IsEqualTo(expiresAt);
        await Assert.That(read.Get("https://other.example.com/")!.RefreshToken).IsEqualTo("refresh-2");
        await Assert.That(read.Get("https://third.example.com")).IsNull();

        var removed = await read.RemoveAsync("https://credible.example.com", CancellationToken.None);
        await Assert.That(removed!.RefreshToken).IsEqualTo("refresh-1");
        await Assert.That(await read.RemoveAsync("https://credible.example.com", CancellationToken.None)).IsNull();
        await Assert.That(new CredentialStore(_environment).Get("https://credible.example.com")).IsNull();
        await Assert.That(new CredentialStore(_environment).Get("https://other.example.com")).IsNotNull();
    }

    [Test]
    public async Task Credentials_ChangedByProcessesAtOnce_KeepEveryLogin()
    {
        // a store each, as in separate processes: each change reads and writes the file under a lock
        await Task.WhenAll(
            Enumerable
                .Range(0, 8)
                .Select(i =>
                    Task.Run(() =>
                        new CredentialStore(_environment).SetAsync(
                            $"https://server{i}.example.com",
                            new StoredLogin { RefreshToken = $"refresh-{i}" },
                            CancellationToken.None
                        )
                    )
                )
        );

        var store = new CredentialStore(_environment);
        for (var i = 0; i < 8; i++)
        {
            await Assert.That(store.Get($"https://server{i}.example.com")?.RefreshToken).IsEqualTo($"refresh-{i}");
        }
    }

    [Test]
    public async Task Credentials_BeingRead_CanBeReplaced()
    {
        var store = new CredentialStore(_environment);
        await store.SetAsync(
            "https://credible.example.com",
            new StoredLogin { RefreshToken = "refresh-1" },
            CancellationToken.None
        );

        // another process reading the file while it's replaced: on Windows the replace waits for it
        var reader = new FileStream(
            ConfigPath(StoredCredentials.FileName),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete
        );
        var write = store.SetAsync(
            "https://credible.example.com",
            new StoredLogin { RefreshToken = "refresh-2" },
            CancellationToken.None
        );
        await Task.Delay(200);
        await reader.DisposeAsync();
        await write;

        await Assert
            .That(new CredentialStore(_environment).Get("https://credible.example.com")!.RefreshToken)
            .IsEqualTo("refresh-2");
    }

    [Test]
    public async Task Credentials_AreNotReadableByOthers()
    {
        await new CredentialStore(_environment).SetAsync(
            "https://credible.example.com",
            new StoredLogin { RefreshToken = "the-refresh-token" },
            CancellationToken.None
        );

        var path = ConfigPath(StoredCredentials.FileName);
        if (OperatingSystem.IsWindows())
        {
            // encrypted for the current user
            var content = Encoding.UTF8.GetString(await File.ReadAllBytesAsync(path));
            await Assert.That(content).DoesNotContain("the-refresh-token");
        }
        else
        {
            await Assert.That(File.GetUnixFileMode(path)).IsEqualTo(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Test]
    public async Task Credentials_ThatCantBeRead_FailWithAHint()
    {
        Directory.CreateDirectory(ConfigPath(""));
        await File.WriteAllTextAsync(ConfigPath(StoredCredentials.FileName), "not what was written");

        var exception = await Assert.ThrowsAsync<CliException>(() =>
            Task.FromResult(new CredentialStore(_environment).Get("https://credible.example.com"))
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.AuthenticationFailed);
        await Assert.That(exception.Message).Contains("credible login");
    }

    [Test]
    public async Task Profiles_RoundTrip_AndKeepTheOthers()
    {
        var configuration = new ConfigurationManager();
        var provider = new ProfileProvider(configuration, _environment) { ExplicitName = "work" };
        await provider.SaveAsync(
            new UserProfile { Server = "https://work.example.com", Environment = "dev" },
            CancellationToken.None
        );
        _environment.Variables[ProfileProvider.Variable] = "home";
        await new ProfileProvider(new ConfigurationManager(), _environment).SaveAsync(
            new UserProfile { Server = "https://home.example.com" },
            CancellationToken.None
        );

        var work = new ProfileProvider(new ConfigurationManager(), _environment) { ExplicitName = "work" }.Get();
        var home = new ProfileProvider(new ConfigurationManager(), _environment).Get();
        _environment.Variables.Remove(ProfileProvider.Variable);
        var empty = new ProfileProvider(new ConfigurationManager(), _environment);

        await Assert.That(work.Server).IsEqualTo("https://work.example.com");
        await Assert.That(work.Environment).IsEqualTo("dev");
        await Assert.That(home.Server).IsEqualTo("https://home.example.com");
        await Assert.That(empty.Name).IsEqualTo(ProfileProvider.DefaultName);
        await Assert.That(empty.Get().Server).IsNull();
        // the profile's server and environment as configuration
        await Assert.That(configuration["Credible:Server:Url"]).IsEqualTo("https://work.example.com");
        await Assert.That(configuration["Credible:Profile:Environment"]).IsEqualTo("dev");
    }

    [Test]
    public async Task Profiles_SavedByProcessesAtOnce_AreAllKept()
    {
        // a provider each, as in several processes
        var names = Enumerable.Range(0, 8).Select(i => $"profile-{i}").ToList();
        await Task.WhenAll(
            names.Select(name =>
                Task.Run(() =>
                    new ProfileProvider(new ConfigurationManager(), _environment) { ExplicitName = name }.SaveAsync(
                        new UserProfile { Server = $"https://{name}.test" },
                        CancellationToken.None
                    )
                )
            )
        );

        foreach (var name in names)
        {
            var profile = new ProfileProvider(new ConfigurationManager(), _environment) { ExplicitName = name }.Get();
            await Assert.That(profile.Server).IsEqualTo($"https://{name}.test");
        }
    }

    [Test]
    public async Task Profiles_BeingRead_CanBeReplaced()
    {
        await new ProfileProvider(new ConfigurationManager(), _environment).SaveAsync(
            new UserProfile { Server = "https://first.test" },
            CancellationToken.None
        );

        // e.g. another command starting: on Windows the replace waits for it
        var reader = new FileStream(ConfigPath(UserConfig.FileName), FileMode.Open, FileAccess.Read, FileShare.Read);
        await Assert
            .That(new ProfileProvider(new ConfigurationManager(), _environment).Get().Server)
            .IsEqualTo("https://first.test");
        var save = new ProfileProvider(new ConfigurationManager(), _environment).SaveAsync(
            new UserProfile { Server = "https://second.test" },
            CancellationToken.None
        );
        await Task.Delay(200);
        await reader.DisposeAsync();
        await save;

        await Assert
            .That(new ProfileProvider(new ConfigurationManager(), _environment).Get().Server)
            .IsEqualTo("https://second.test");
    }

    [Test]
    public async Task FileLock_HeldTooLong_SaysTheFileIsInUse()
    {
        var path = ConfigPath("file.json");
        await using var held = await FileLock.AcquireAsync(path, CancellationToken.None);

        var exception = await Assert.ThrowsAsync<CliException>(() =>
            FileLock.AcquireAsync(path, CancellationToken.None, TimeSpan.FromMilliseconds(200))
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.UnknownError);
        await Assert.That(exception.Message).Contains($"{path} is in use by another command");
    }

    [Test]
    public async Task FileLock_Released_CanBeTakenAgain()
    {
        var path = ConfigPath("file.json");
        await (await FileLock.AcquireAsync(path, CancellationToken.None)).DisposeAsync();

        await using var again = await FileLock.AcquireAsync(path, CancellationToken.None, TimeSpan.Zero);
    }

    [Test]
    [Arguments("https://credible.test", "https://credible.test/", true)]
    // the host isn't case-sensitive
    [Arguments("https://Credible.TEST/credible", "https://credible.test/credible", true)]
    // the path is: these are two logins
    [Arguments("https://credible.test/Credible", "https://credible.test/credible", false)]
    [Arguments("https://credible.test", "https://other.test", false)]
    [Arguments(null, "https://credible.test", false)]
    public async Task SameServer_IsTheSameLogin(string? a, string b, bool same)
    {
        await Assert.That(CredentialStore.IsSameServer(a, b)).IsEqualTo(same);
    }

    [Test]
    public async Task Profiles_ThatCantBeRead_FailAsInvalidArgument()
    {
        Directory.CreateDirectory(ConfigPath(""));
        await File.WriteAllTextAsync(ConfigPath(UserConfig.FileName), "{ not json");

        var exception = await Assert.ThrowsAsync<CliException>(() =>
            Task.FromResult(new ProfileProvider(new ConfigurationManager(), _environment).Get())
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }

    [Test]
    [Arguments("../escape")]
    [Arguments("with space")]
    public async Task ProfileName_MustBeSafe(string name)
    {
        _environment.Variables[ProfileProvider.Variable] = name;

        var exception = await Assert.ThrowsAsync<CliException>(() =>
            Task.FromResult(new ProfileProvider(new ConfigurationManager(), _environment).Name)
        );

        await Assert.That(exception!.ExitCode).IsEqualTo(Globals.ExitCodes.InvalidArgument);
    }
}
