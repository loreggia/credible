namespace Credible.Server.DataAccess.Entities;

public class Secret : Entity
{
    public Folder Folder { get; set; } = null!;

    public long FolderId { get; set; }

    public string Name { get; set; } = null!;

    public List<Permission> Permissions { get; set; } = new List<Permission>();

    public byte[]? Value { get; set; }
}
