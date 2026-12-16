using Credible.CLI.Configuration;
using Microsoft.Extensions.Configuration;

namespace Credible.CLI.Manifest;

/// <summary>
/// The server, environment and scope of the project's <c>credible.json</c> as configuration. The source sits between
/// <c>appsettings.json</c> and the environment variables (see <see cref="Insert"/>), so the manifest wins over
/// <c>appsettings.json</c> and loses to environment variables and options. It is empty until
/// <see cref="ManifestProvider"/> has read the manifest.
/// </summary>
public sealed class ManifestConfigurationSource : IConfigurationSource
{
    public ManifestConfigurationProvider Provider { get; } = new();

    public IConfigurationProvider Build(IConfigurationBuilder builder) => Provider;

    /// <summary>
    /// Adds the source to the configuration just before the environment variables, or first if there are none.
    /// </summary>
    public static ManifestConfigurationSource Insert(IConfigurationManager configuration)
    {
        if (configuration.Sources.OfType<ManifestConfigurationSource>().FirstOrDefault() is { } existing)
        {
            return existing;
        }

        var source = new ManifestConfigurationSource();
        var index = configuration
            .Sources.Select((s, i) => (s, i))
            .FirstOrDefault(
                t =>
                    t.s
                    is Microsoft.Extensions.Configuration.EnvironmentVariables.EnvironmentVariablesConfigurationSource,
                (null!, 0)
            )
            .i;
        configuration.Sources.Insert(index, source);
        return source;
    }
}

public sealed class ManifestConfigurationProvider : ConfigurationProvider
{
    public void Set(ProjectManifest manifest)
    {
        var data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(manifest.Server))
        {
            data[$"{ServerOptions.Section}:{nameof(ServerOptions.Url)}"] = manifest.Server;
        }

        if (!string.IsNullOrWhiteSpace(manifest.Environment))
        {
            // its own key, since CREDIBLE_ENVIRONMENT wins over it but not over Credible:Environment
            data[EnvironmentOptions.ManifestKey] = manifest.Environment;
        }

        if (!string.IsNullOrWhiteSpace(manifest.Scope))
        {
            // its own key, like the environment, since CREDIBLE_SCOPE wins over it
            data[ScopeOptions.ManifestKey] = manifest.Scope;
        }

        Data = data;
        OnReload();
    }
}
