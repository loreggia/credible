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

    public List<UserGroupEntity> Groups { get; set; } = new List<UserGroupEntity>();

    public DateTimeOffset Modified { get; set; }

    public string Modifier { get; set; } = null!;

    public List<PermissionEntity> Permissions { get; set; } = new List<PermissionEntity>();

    public Guid Uid { get; set; }
}
