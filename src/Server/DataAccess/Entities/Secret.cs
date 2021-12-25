namespace Credible.Server.DataAccess.Entities;

public class Secret
{
    [Key]
    public long Id { get; set; }

    public string Name { get; set; } = null!;

    public byte[]? Value { get; set; }
}
