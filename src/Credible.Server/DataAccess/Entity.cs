namespace Credible.Server.DataAccess;

public abstract class Entity : IEntity
{
    protected Entity()
    {
        Uid = Guid.NewGuid();
        Created = DateTimeOffset.Now;
        Modified = DateTimeOffset.Now;
    }

    public DateTimeOffset Created { get; set; }

    public string Creator { get; set; } = null!;

    [Key]
    public long Id { get; set; }

    public DateTimeOffset Modified { get; set; }

    public string Modifier { get; set; } = null!;

    public Guid Uid { get; set; }
}
