namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// A value of a secret: its default value (no environment) or the value overridden for an environment. A secret has at
/// most one value per environment and one default. A value secret's values hold <see cref="Value"/>, a file secret's
/// values hold a file (<see cref="Content"/>, <see cref="FileName"/> and <see cref="ContentType"/>). It's the current
/// value; every value that was set is also kept as a <see cref="SecretValueVersionEntity"/>.
/// </summary>
public class SecretValueEntity : Entity
{
    [ExcludeFromAudit]
    public byte[]? Content { get; set; }

    [MaxLength(255)]
    public string? ContentType { get; set; }

    /// <summary>
    /// The environment the value is overridden for, or null for the default value.
    /// </summary>
    public EnvironmentEntity? Environment { get; set; }

    public long? EnvironmentId { get; set; }

    [MaxLength(255)]
    public string? FileName { get; set; }

    public SecretEntity Secret { get; set; } = null!;

    public long SecretId { get; set; }

    [ExcludeFromAudit]
    public string? Value { get; set; }

    /// <summary>
    /// The number of the value's version, see <see cref="SecretValueVersionEntity"/>.
    /// </summary>
    public int Version { get; set; }
}
