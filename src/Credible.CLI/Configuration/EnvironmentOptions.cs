namespace Credible.CLI.Configuration;

/// <summary>
/// The environment whose secret values the CLI reads, from <c>--environment</c>, <c>Credible:Environment</c>
/// (<c>Credible__Environment</c>) or <c>CREDIBLE_ENVIRONMENT</c>, in this order. Without one, the default values are
/// read.
/// </summary>
public class EnvironmentOptions
{
    public const string Key = "Credible:Environment";

    public const string Variable = "CREDIBLE_ENVIRONMENT";

    /// <summary>
    /// The environment's name, or null for the default values.
    /// </summary>
    public string? Name { get; set; }
}
