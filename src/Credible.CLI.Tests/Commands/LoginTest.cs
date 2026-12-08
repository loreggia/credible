using Credible.CLI.Login;
using Credible.Shared.Models.Authentication;

namespace Credible.CLI.Tests.Commands;

/// <summary>
/// The commands of the user's login against a stub of the server's OpenID Connect endpoints, without a client: the
/// user's login is used.
/// </summary>
public abstract class LoginTest : IDisposable
{
    protected const string Server = StubOidcServer.Url;

    protected LoginTest()
    {
        Host.Configuration.Remove("Credible:Authentication:ClientId");
        Host.Configuration.Remove("Credible:Authentication:ClientKey");
        Host.AuthenticationServer = OidcServer;
        Host.TimeProvider = new InstantDelays();
        Host.Api.Identity = new(IdentityType.User, Guid.NewGuid().ToString("D"), "Jane", "jane@example.com");
    }

    protected CliTestHost Host { get; } = new();

    protected StubOidcServer OidcServer { get; } = new();

    protected string Messages => string.Join("\n", Host.Logs.Entries.Select(e => e.Message));

    public void Dispose()
    {
        Host.Dispose();
        GC.SuppressFinalize(this);
    }

    protected async Task WriteProfileAsync(string server, string environment)
    {
        var configDirectory = ConfigDirectory.Get(Host.Environment);
        Directory.CreateDirectory(configDirectory);
        await File.WriteAllTextAsync(
            Path.Combine(configDirectory, UserConfig.FileName),
            $$"""{ "profiles": { "default": { "server": "{{server}}", "environment": "{{environment}}" } } }"""
        );
    }

    protected Task<string> ReadProfileAsync() =>
        File.ReadAllTextAsync(Path.Combine(ConfigDirectory.Get(Host.Environment), UserConfig.FileName));
}
