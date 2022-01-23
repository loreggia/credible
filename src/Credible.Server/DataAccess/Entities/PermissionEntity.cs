using Credible.Shared.Models.Permissions;

namespace Credible.Server.DataAccess.Entities;

public class PermissionEntity : Entity
{
    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    public PermissionLevel Level { get; set; }

    public UserEntity? User { get; set; }

    public UserGroupEntity? UserGroup { get; set; } = null!;

    public long? UserGroupId { get; set; }

    public long? UserId { get; set; }
}
