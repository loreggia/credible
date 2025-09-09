using Microsoft.AspNetCore.Identity;

namespace Credible.Server.DataAccess.Entities;

public class UserEntity : IdentityUser<long>, IEntity
{
    public UserEntity()
    {
        Uid = Guid.NewGuid();
        Created = DateTimeOffset.Now;
        Modified = DateTimeOffset.Now;
    }

    public DateTimeOffset Created { get; set; }

    public string Creator { get; set; } = null!;

    public List<UserGroupEntity> Groups { get; set; } = [];

    public DateTimeOffset Modified { get; set; }

    public string Modifier { get; set; } = null!;

    public List<PermissionEntity> Permissions { get; set; } = [];

    public List<RoleEntity> Roles { get; set; } = [];

    public Guid Uid { get; set; }
}
