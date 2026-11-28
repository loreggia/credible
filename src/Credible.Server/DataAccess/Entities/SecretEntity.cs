using Credible.Shared.Models.Secrets;

namespace Credible.Server.DataAccess.Entities;

public class SecretEntity : Entity
{
    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    /// <summary>
    /// Whether the values hold text or files.
    /// </summary>
    public SecretKind Kind { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>
    /// The default value and the values overridden per environment.
    /// </summary>
    public List<SecretValueEntity> Values { get; set; } = [];

    /// <summary>
    /// The versions of the default value and of the overrides.
    /// </summary>
    public List<SecretValueVersionEntity> Versions { get; set; } = [];
}
