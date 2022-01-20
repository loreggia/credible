namespace Credible.Server.DataAccess.Entities;

public class UserGroupEntity : Entity
{
    [MaxLength(255)]
    public string Name { get; set; } = null!;

    public List<PermissionEntity> Permissions { get; set; } = new List<PermissionEntity>();

    public List<UserEntity> Users { get; set; } = new List<UserEntity>();
}
