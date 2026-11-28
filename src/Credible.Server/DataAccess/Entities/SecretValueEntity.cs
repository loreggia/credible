namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// A value of a secret: its default value (no environment) or the value overridden for an environment. A secret has at
/// most one value per environment and one default.
/// </summary>
public class SecretValueEntity : Entity
{
    /// <summary>
    /// The environment the value is overridden for, or null for the default value.
    /// </summary>
    public EnvironmentEntity? Environment { get; set; }

    public long? EnvironmentId { get; set; }

    public SecretEntity Secret { get; set; } = null!;

    public long SecretId { get; set; }

    [ExcludeFromAudit]
    public string? Value { get; set; }
}
