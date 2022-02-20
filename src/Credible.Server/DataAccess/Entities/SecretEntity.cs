namespace Credible.Server.DataAccess.Entities;

public class SecretEntity : Entity
{
    public List<SecretFileEntity> Files { get; set; } = new();

    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    public string Name { get; set; } = null!;

    public string? Value { get; set; }
}
