using Microsoft.AspNetCore.Identity;

namespace Credible.Server.DataAccess.Entities;

public class User : IdentityUser<long>, IEntity
{
    public User()
    {
        Uid = Guid.NewGuid();
        Created = DateTimeOffset.Now;
        Modified = DateTimeOffset.Now;
    }

    public DateTimeOffset Created { get; set; }

    public string Creator { get; set; } = null!;

    public List<UserGroup> Groups { get; set; } = new List<UserGroup>();

    public DateTimeOffset Modified { get; set; }

    public string Modifier { get; set; } = null!;

    public List<Permission> Permissions { get; set; } = new List<Permission>();

    public Guid Uid { get; set; }
}
