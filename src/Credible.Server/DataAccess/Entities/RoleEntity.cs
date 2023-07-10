using Microsoft.AspNetCore.Identity;

namespace Credible.Server.DataAccess.Entities;

public class RoleEntity : IdentityRole<long>
{
    public RoleEntity()
    {
        Uid = Guid.NewGuid();
    }

    public Guid Uid { get; set; }

    public List<UserEntity> Users { get; set; } = new();
}
