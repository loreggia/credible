namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// A version of a secret's default value or of its override for an environment. Every value that's set is kept as a
/// version, numbered per secret and environment; the newest is the current value, which is also held by the
/// <see cref="SecretValueEntity"/>. Versions don't change once they're written, and old ones are removed by
/// <see cref="Jobs.SecretVersionCleanupJob"/>. <see cref="Entity.Created"/> and <see cref="Entity.Creator"/> say
/// when and by whom the version was set.
/// </summary>
/// <remarks>
/// Not audited: the change of the secret value that writes a version is.
/// </remarks>
[ExcludeFromAudit]
public class SecretValueVersionEntity : Entity
{
    [ExcludeFromAudit]
    public byte[]? Content { get; set; }

    [MaxLength(255)]
    public string? ContentType { get; set; }

    /// <summary>
    /// The environment of the override the version belongs to, or null for a version of the default value.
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
    /// The version's number, starting at 1 for each secret and environment.
    /// </summary>
    public int Version { get; set; }
}
