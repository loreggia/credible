using Credible.Shared;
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

    /// <summary>
    /// The language the user chose, one of <see cref="Languages.Supported"/>, or null for their browser's.
    /// </summary>
    [MaxLength(16)]
    public string? Language { get; set; }

    public DateTimeOffset Modified { get; set; }

    public string Modifier { get; set; } = null!;

    public List<PermissionEntity> Permissions { get; set; } = [];

    public List<RoleEntity> Roles { get; set; } = [];

    public Guid Uid { get; set; }
}
