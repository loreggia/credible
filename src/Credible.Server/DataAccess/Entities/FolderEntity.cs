namespace Credible.Server.DataAccess.Entities;

public class FolderEntity : Entity
{
    public List<FolderEntity> Children { get; set; } = [];

    public string? Icon { get; set; }

    [MaxLength(255)]
    public string Name { get; set; } = null!;

    public FolderEntity? Parent { get; set; }

    public long? ParentId { get; set; }

    public List<PermissionEntity> Permissions { get; set; } = [];

    public List<SecretEntity> Secrets { get; set; } = [];

    public int SortOrder { get; set; }

    public List<TransformEntity> Transforms { get; set; } = [];
}
