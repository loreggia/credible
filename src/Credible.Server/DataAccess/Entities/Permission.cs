using Credible.Shared.Models.Permissions;

namespace Credible.Server.DataAccess.Entities;

public class Permission : Entity
{
    public Folder? Folder { get; set; }

    public long? FolderId { get; set; }

    public PermissionLevel Level { get; set; }

    public Secret? Secret { get; set; }

    public long? SecretId { get; set; }

    public User? User { get; set; }

    public UserGroup? UserGroup { get; set; } = null!;

    public long? UserGroupId { get; set; }

    public long? UserId { get; set; }
}
