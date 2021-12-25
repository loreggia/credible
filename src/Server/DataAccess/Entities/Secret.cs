using Credible.Server.Infrastructure;

namespace Credible.Server.DataAccess.Entities;

public class Secret : IIdentifiable
{
    [Key]
    public long Id { get; set; }

    public string Name { get; set; } = null!;

    public Guid Uid { get; set; }
    public byte[]? Value { get; set; }
}
