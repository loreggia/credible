namespace Credible.CLI.Login;

/// <summary>
/// The user's CLI configuration directory, with the profiles (<c>config.json</c>) and the stored logins
/// (<c>credentials.json</c>): <c>%APPDATA%\credible</c> on Windows, <c>$XDG_CONFIG_HOME/credible</c> (by default
/// <c>~/.config/credible</c>) elsewhere, or the directory of <c>CREDIBLE_CONFIG_DIR</c>.
/// </summary>
public static class ConfigDirectory
{
    /// <summary>
    /// The environment variable that overrides the directory.
    /// </summary>
    public const string Variable = "CREDIBLE_CONFIG_DIR";

    public static string Get(ICliEnvironment environment)
    {
        if (environment.GetEnvironmentVariable(Variable) is { Length: > 0 } explicitDirectory)
        {
            return Path.GetFullPath(explicitDirectory, environment.CurrentDirectory);
        }

        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "credible");
        }

        var configHome = environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
        if (string.IsNullOrEmpty(configHome) || !Path.IsPathRooted(configHome))
        {
            configHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        return Path.Combine(configHome, "credible");
    }
}
