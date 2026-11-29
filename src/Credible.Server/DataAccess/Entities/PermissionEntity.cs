using Credible.Shared.Models.Permissions;

namespace Credible.Server.DataAccess.Entities;

public class PermissionEntity : Entity
{
    /// <summary>
    /// The environments the permission is limited to; empty for every environment. Outside them, the permission
    /// grants at most Read on the folder (its default values and its items).
    /// </summary>
    public List<PermissionEnvironmentEntity> Environments { get; set; } = [];

    public FolderEntity Folder { get; set; } = null!;

    public long FolderId { get; set; }

    public PermissionLevel Level { get; set; }

    public Guid ObjectUid { get; set; }

    public PermissionType Type { get; set; }
}
