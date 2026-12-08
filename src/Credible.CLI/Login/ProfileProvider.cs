using System.Text.Json;
using Credible.CLI.Configuration;
using Microsoft.Extensions.Configuration;

namespace Credible.CLI.Login;

/// <summary>
/// The user's profile in <c>config.json</c> (<see cref="ConfigDirectory"/>): the one of <c>--profile</c> or
/// <c>CREDIBLE_PROFILE</c>, else <c>default</c>. It's read once, when the first command needs the configuration, and its
/// server and environment become configuration below the project's <c>credible.json</c>
/// (<see cref="ProfileConfigurationSource"/>).
/// </summary>
public interface IProfileProvider
{
    /// <summary>
    /// The profile of <c>--profile</c>; set while the command line is parsed, before the profile is read.
    /// </summary>
    string? ExplicitName { get; set; }

    /// <summary>
    /// The profile's name.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// The profile, empty if it isn't stored. A <c>config.json</c> that can't be read fails with
    /// <see cref="Globals.ExitCodes.InvalidArgument"/>.
    /// </summary>
    UserProfile Get();

    /// <summary>
    /// Stores the profile, keeping the other profiles of <c>config.json</c>.
    /// </summary>
    Task SaveAsync(UserProfile profile, CancellationToken cancellationToken);
}

public sealed class ProfileProvider : IProfileProvider
{
    public const string DefaultName = "default";

    /// <summary>
    /// The environment variable with the profile's name.
    /// </summary>
    public const string Variable = "CREDIBLE_PROFILE";

    private readonly ProfileConfigurationSource _configuration;
    private readonly ICliEnvironment _environment;
    private readonly Lock _lock = new();
    private UserProfile? _profile;

    public ProfileProvider(IConfigurationManager configuration, ICliEnvironment environment)
    {
        _configuration = ProfileConfigurationSource.Insert(configuration);
        _environment = environment;
    }

    public string? ExplicitName { get; set; }

    public string Name
    {
        get
        {
            var name = ExplicitName ?? _environment.GetEnvironmentVariable(Variable);
            if (string.IsNullOrWhiteSpace(name))
            {
                return DefaultName;
            }

            if (!IsValidName(name))
            {
                throw new CliException(
                    Globals.ExitCodes.InvalidArgument,
                    logMessage: true,
                    $"The profile name '{name}' is invalid: use letters, digits, '.', '_' and '-'."
                );
            }

            return name;
        }
    }

    private string FilePath => Path.Combine(ConfigDirectory.Get(_environment), UserConfig.FileName);

    public UserProfile Get()
    {
        lock (_lock)
        {
            if (_profile == null)
            {
                var config = Read();
                _profile = config.Profiles.GetValueOrDefault(Name) ?? new UserProfile();
                _configuration.Provider.Set(_profile);
            }

            return _profile;
        }
    }

    public async Task SaveAsync(UserProfile profile, CancellationToken cancellationToken)
    {
        // while no other command changes config.json, so neither loses the other's profile
        await using (await FileLock.AcquireAsync(FilePath, cancellationToken))
        {
            var config = Read();
            config.Profiles[Name] = profile;
            var content = JsonSerializer.SerializeToUtf8Bytes(config, LoginJsonContext.Default.UserConfig);
            await PrivateFile.WriteAsync(FilePath, content, CancellationToken.None);
        }

        lock (_lock)
        {
            _profile = profile;
            _configuration.Provider.Set(profile);
        }
    }

    public static bool IsValidName(string name) =>
        name.Length is > 0 and <= 64 && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-');

    private UserConfig Read()
    {
        var path = FilePath;
        if (!File.Exists(path))
        {
            return new UserConfig();
        }

        try
        {
            var config = JsonSerializer.Deserialize(PrivateFile.ReadAllBytes(path), LoginJsonContext.Default.UserConfig)
                ?? new UserConfig();
            // case-sensitive like the file, whatever the deserializer created
            config.Profiles = new Dictionary<string, UserProfile>(config.Profiles, StringComparer.Ordinal);
            return config;
        }
        catch (FileNotFoundException)
        {
            return new UserConfig();
        }
        catch (JsonException ex)
        {
            throw new CliException(
                Globals.ExitCodes.InvalidArgument,
                logMessage: true,
                $"The CLI configuration {path} is invalid: {ex.Message}"
            );
        }
    }
}

/// <summary>
/// The server and environment of the user's profile as configuration, just below the project's <c>credible.json</c>
/// (<see cref="Manifest.ManifestConfigurationSource"/>): the manifest, environment variables and options win over it.
/// It is empty until <see cref="ProfileProvider"/> has read the profile.
/// </summary>
public sealed class ProfileConfigurationSource : IConfigurationSource
{
    public ProfileConfigurationProvider Provider { get; } = new();

    public IConfigurationProvider Build(IConfigurationBuilder builder) => Provider;

    /// <summary>
    /// Adds the source to the configuration just before the manifest's (which must be added first).
    /// </summary>
    public static ProfileConfigurationSource Insert(IConfigurationManager configuration)
    {
        if (configuration.Sources.OfType<ProfileConfigurationSource>().FirstOrDefault() is { } existing)
        {
            return existing;
        }

        var manifest = Manifest.ManifestConfigurationSource.Insert(configuration);
        var source = new ProfileConfigurationSource();
        configuration.Sources.Insert(configuration.Sources.IndexOf(manifest), source);
        return source;
    }
}

public sealed class ProfileConfigurationProvider : ConfigurationProvider
{
    public void Set(UserProfile profile)
    {
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(profile.Server))
        {
            data[$"{ServerOptions.Section}:{nameof(ServerOptions.Url)}"] = profile.Server;
            data[EnvironmentOptions.ProfileServerKey] = profile.Server;
        }

        if (!string.IsNullOrWhiteSpace(profile.Environment))
        {
            data[EnvironmentOptions.ProfileKey] = profile.Environment;
        }

        Data = data;
        OnReload();
    }
}
