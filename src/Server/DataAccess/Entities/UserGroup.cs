namespace Credible.Server.DataAccess.Entities;

public class UserGroup : Entity
{
    [MaxLength(255)]
    public string Name { get; set; } = null!;

    public List<Permission> Permissions { get; set; } = new List<Permission>();

    public List<User> Users { get; set; } = new List<User>();
}
