namespace Credible.Server.DataAccess.Entities;

public class Folder : Entity
{
    public List<Folder> Children { get; set; } = new List<Folder>();

    public string? Icon { get; set; }

    [MaxLength(255)]
    public string Name { get; set; } = null!;

    public Folder? Parent { get; set; }

    public long? ParentId { get; set; }

    public List<Permission> Permissions { get; set; } = new List<Permission>();

    public List<Secret> Secrets { get; set; } = new List<Secret>();
}
