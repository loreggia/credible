using Credible.Shared.Models.Permissions;

namespace Credible.Server.DataAccess.Entities;

public class PermissionEntity : Entity
{
    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    public PermissionLevel Level { get; set; }

    public Guid ObjectUid { get; set; }

    public PermissionType Type { get; set; }
}
