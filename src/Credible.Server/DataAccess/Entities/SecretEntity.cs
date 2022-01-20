namespace Credible.Server.DataAccess.Entities;

public class SecretEntity : Entity
{
    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    public string Name { get; set; } = null!;

    public byte[]? Value { get; set; }
}
