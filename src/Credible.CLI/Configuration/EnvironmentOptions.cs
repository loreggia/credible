namespace Credible.CLI.Configuration;

/// <summary>
/// The environment whose secret values the CLI reads, from <c>--environment</c>, <c>Credible:Environment</c>
/// (<c>Credible__Environment</c>), <c>CREDIBLE_ENVIRONMENT</c> or the project's <c>credible.json</c>, in this order.
/// Without one, the default values are read.
/// </summary>
public class EnvironmentOptions
{
    public const string Key = "Credible:Environment";

    public const string Variable = "CREDIBLE_ENVIRONMENT";

    /// <summary>
    /// The environment of the project's <c>credible.json</c>, see <see cref="Manifest.ManifestConfigurationSource"/>.
    /// </summary>
    public const string ManifestKey = "Credible:Manifest:Environment";

    /// <summary>
    /// The environment's name, or null for the default values.
    /// </summary>
    public string? Name { get; set; }
}
