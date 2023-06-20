namespace Credible.Server.DataAccess.Entities;

public class TransformStepEntity : Entity
{
    public string? Name { get; set; }

    public string? Options { get; set; }

    [Required]
    public TransformEntity Transform { get; set; } = null!;

    public long TransformId { get; set; }

    [Required]
    public string Type { get; set; } = null!;
}
