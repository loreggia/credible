using Credible.Shared.Models.Permissions;

namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// The level a role grants on one <see cref="PermissionArea"/>.
/// </summary>
public class RolePermissionEntity
{
    public PermissionArea Area { get; set; }

    [Key]
    public long Id { get; set; }

    public PermissionLevel Level { get; set; }

    public RoleEntity Role { get; set; } = null!;

    public long RoleId { get; set; }
}
