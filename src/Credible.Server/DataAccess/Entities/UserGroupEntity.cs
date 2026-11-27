namespace Credible.Server.DataAccess.Entities;

public class UserGroupEntity : Entity
{
    [MaxLength(255)]
    public string Name { get; set; } = null!;

    public List<PermissionEntity> Permissions { get; set; } = [];

    public List<RoleEntity> Roles { get; set; } = [];

    public List<UserEntity> Users { get; set; } = [];
}
