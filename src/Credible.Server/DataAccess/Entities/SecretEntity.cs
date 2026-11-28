namespace Credible.Server.DataAccess.Entities;

public class SecretEntity : Entity
{
    public List<SecretFileEntity> Files { get; set; } = [];

    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>
    /// The default value and the values overridden per environment.
    /// </summary>
    public List<SecretValueEntity> Values { get; set; } = [];
}
