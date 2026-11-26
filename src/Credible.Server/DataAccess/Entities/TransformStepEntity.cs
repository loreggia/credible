namespace Credible.Server.DataAccess.Entities;

public class TransformStepEntity : Entity
{
    public string? Name { get; set; }

    public string? Options { get; set; }

    /// <summary>
    /// The position of the step in its transform; steps with the same order (from before it was saved) run in the
    /// order they were created.
    /// </summary>
    public int Order { get; set; }

    [Required]
    public TransformEntity Transform { get; set; } = null!;

    public long TransformId { get; set; }

    [Required]
    public string Type { get; set; } = null!;
}
