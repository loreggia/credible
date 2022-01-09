using Microsoft.AspNetCore.Identity;

namespace Credible.Server.DataAccess.Entities;

public class Role : IdentityRole<long>
{
    public Role()
    {
        Uid = Guid.NewGuid();
    }

    public Guid Uid { get; set; }
}
