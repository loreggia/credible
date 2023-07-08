namespace Credible.Server.DataAccess.Entities;

public class FolderEntity : Entity
{
    public List<FolderEntity> Children { get; set; } = new List<FolderEntity>();

    public string? Icon { get; set; }

    [MaxLength(255)]
    public string Name { get; set; } = null!;

    public FolderEntity? Parent { get; set; }

    public long? ParentId { get; set; }

    public List<PermissionEntity> Permissions { get; set; } = new List<PermissionEntity>();

    public List<SecretEntity> Secrets { get; set; } = new List<SecretEntity>();

    public int SortOrder { get; set; }
}
