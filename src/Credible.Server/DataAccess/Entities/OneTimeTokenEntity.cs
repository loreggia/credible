using Credible.Shared.Models.Authentication;

namespace Credible.Server.DataAccess.Entities;

public class OneTimeTokenEntity
{
    public OneTimeTokenEntity()
    {
        Uid = Guid.NewGuid();
    }

    [Required]
    public DateTimeOffset ExpiresAt { get; set; }

    [Required]
    public IdentityType IdentityType { get; set; }

    [Required]
    public Guid IdentityUid { get; set; }

    public string? Scopes { get; set; }

    [Required]
    [ExcludeFromAudit]
    public Guid Token { get; set; }

    [Key]
    public Guid Uid { get; set; }
}
