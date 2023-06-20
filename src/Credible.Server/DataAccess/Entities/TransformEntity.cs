namespace Credible.Server.DataAccess.Entities;

public class TransformEntity : Entity
{
    [Required]
    public string Name { get; set; } = null!;

    public List<TransformStepEntity> Steps { get; set; } = new();
}
