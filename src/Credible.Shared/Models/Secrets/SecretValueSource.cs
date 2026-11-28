namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Where the value of a secret comes from for an environment.
/// </summary>
public enum SecretValueSource
{
    /// <summary>
    /// The secret has no value for the environment: no override and no default.
    /// </summary>
    None = 0,

    /// <summary>
    /// The default value, used by every environment without an override.
    /// </summary>
    Default = 1,

    /// <summary>
    /// A value overridden for the environment.
    /// </summary>
    Override = 2,
}
