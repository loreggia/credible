namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// A data key (DEK) that encrypts sensitive values in the database, stored wrapped by a key-encryption key (KEK) that
/// is kept outside of it (<see cref="Encryption.EncryptionOptions"/>). Rotating the KEK only wraps the data keys
/// again. The newest data key encrypts new values; the rows encrypted with a key reference it, so it can't be removed
/// while it's in use.
/// </summary>
[ExcludeFromAudit]
public class DataKeyEntity
{
    /// <summary>
    /// When the key was generated.
    /// </summary>
    public DateTimeOffset Created { get; set; }

    [Key]
    public long Id { get; set; }

    /// <summary>
    /// The <see cref="Encryption.IKeyEncryptionKey.Id"/> of the KEK that wraps the key.
    /// </summary>
    [MaxLength(200)]
    public string KekId { get; set; } = null!;

    /// <summary>
    /// The key, wrapped by the KEK.
    /// </summary>
    [Required]
    public byte[] WrappedKey { get; set; } = null!;
}
