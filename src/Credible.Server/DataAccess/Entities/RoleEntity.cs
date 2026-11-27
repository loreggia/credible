using Microsoft.AspNetCore.Identity;

namespace Credible.Server.DataAccess.Entities;

public class RoleEntity : IdentityRole<long>
{
    public RoleEntity()
    {
        Uid = Guid.NewGuid();
    }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public List<RolePermissionEntity> Permissions { get; set; } = [];

    public Guid Uid { get; set; }

    public List<UserGroupEntity> UserGroups { get; set; } = [];

    public List<UserEntity> Users { get; set; } = [];
}
