using Microsoft.Extensions.Configuration.EnvironmentVariables;

namespace Credible.Server.Infrastructure.Configuration;

/// <summary>
/// Adds the runtime settings stored in the database to the configuration. The provider has to be in the configuration
/// before the database can be read, so it starts empty: <see cref="RuntimeSettingsLoader"/> fills it on startup, after
/// a setting is saved, and periodically to pick up changes made by other instances.
/// </summary>
public sealed class DatabaseConfigurationSource : IConfigurationSource
{
    /// <summary>
    /// The provider, the same one every time the configuration is built.
    /// </summary>
    public DatabaseConfigurationProvider Provider { get; } = new();

    public IConfigurationProvider Build(IConfigurationBuilder builder) => Provider;
}

/// <summary>
/// The configuration values of the runtime settings, see <see cref="DatabaseConfigurationSource"/>. The keys needed to
/// connect to the database (<c>Credible:Database:*</c>, <c>ConnectionStrings:*</c>) are never taken from it.
/// </summary>
public sealed class DatabaseConfigurationProvider : ConfigurationProvider
{
    private static readonly string[] IgnoredSections = ["Credible:Database", "ConnectionStrings"];

    /// <summary>
    /// Whether a key is never read from the database, because the database can't be reached without it.
    /// </summary>
    /// <param name="key">The configuration key.</param>
    public static bool IsIgnored(string key) =>
        IgnoredSections.Any(section =>
            key.Equals(section, StringComparison.OrdinalIgnoreCase)
            || key.StartsWith(section + ConfigurationPath.KeyDelimiter, StringComparison.OrdinalIgnoreCase)
        );

    // the values are only replaced by Set, so rebuilding the configuration doesn't lose them
    public override void Load() { }

    /// <summary>
    /// Replaces the values, and signals a reload if they changed, so <c>IOptionsMonitor</c> and
    /// <c>IOptionsSnapshot</c> see the new values. Ignored keys are left out.
    /// </summary>
    /// <param name="values">The values by configuration key.</param>
    /// <returns>Whether the values changed.</returns>
    public bool Set(IEnumerable<KeyValuePair<string, string?>> values)
    {
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in values)
        {
            if (!IsIgnored(key))
            {
                data[key] = value;
            }
        }

        lock (this)
        {
            if (
                data.Count == Data.Count
                && data.All(e => Data.TryGetValue(e.Key, out var current) && current == e.Value)
            )
            {
                return false;
            }

            Data = data;
        }

        OnReload();
        return true;
    }
}

public static class DatabaseConfigurationExtensions
{
    /// <summary>
    /// Adds the runtime settings from the database after the configuration files and before the environment variables
    /// and the command line, so these can pin a value that administrators then can't change.
    /// </summary>
    /// <param name="builder">The configuration.</param>
    /// <returns>The provider, which <see cref="RuntimeSettingsLoader"/> fills.</returns>
    public static DatabaseConfigurationProvider AddRuntimeSettings(this IConfigurationBuilder builder)
    {
        var source = new DatabaseConfigurationSource();
        var sources = builder.Sources;

        var index = -1;
        for (var i = 0; i < sources.Count; i++)
        {
            if (sources[i] is FileConfigurationSource)
            {
                index = i + 1;
            }
        }

        if (index < 0)
        {
            // no files: before the environment variables without a prefix (the prefixed ones are for the host)
            index = Enumerable
                .Range(0, sources.Count)
                .FirstOrDefault(
                    i => sources[i] is EnvironmentVariablesConfigurationSource { Prefix: null or "" },
                    sources.Count
                );
        }

        sources.Insert(index, source);
        return source.Provider;
    }
}
