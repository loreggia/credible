namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// A value of a secret: its default value (no environment) or the value overridden for an environment. A secret has at
/// most one value per environment and one default. A value secret's values hold <see cref="Value"/>, a file secret's
/// values hold a file (<see cref="Content"/>, <see cref="FileName"/> and <see cref="ContentType"/>). It's the current
/// value; every value that was set is also kept as a <see cref="SecretValueVersionEntity"/>.
/// </summary>
public class SecretValueEntity : Entity, ISecretValueData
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

    /// <inheritdoc />
    public long? KeyId { get; set; }

    /// <inheritdoc />
    public long? Size { get; set; }

    /// <summary>
    /// The number of the value's version, see <see cref="SecretValueVersionEntity"/>.
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// When the value was revoked, e.g. because it leaked; null if it isn't. A revoked value can't be read until a new
    /// value is set or the revocation is undone.
    /// </summary>
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>
    /// Who revoked the value.
    /// </summary>
    [MaxLength(255)]
    public string? RevokedBy { get; set; }

    /// <summary>
    /// Why the value was revoked, if given.
    /// </summary>
    [MaxLength(1000)]
    public string? RevocationReason { get; set; }

    /// <summary>
    /// When the value expires, or null if it doesn't. An expired value is still served unless
    /// <see cref="Features.Secrets.SecretsOptions.BlockExpired"/> is set.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    /// <summary>
    /// The last expiry mail that was sent for the value, so each is sent once; reset when <see cref="ExpiresAt"/>
    /// changes.
    /// </summary>
    [ExcludeFromAudit]
    [HideInAudit]
    public SecretExpiryNotice ExpiryNotice { get; set; }
}
