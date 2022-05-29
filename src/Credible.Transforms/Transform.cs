namespace Credible.Transforms;

public class Transform
{
    public Transform(Guid uid)
    {
        Steps = new List<TransformStep>();
        Uid = uid;
    }

    public string? Input { get; set; }
    public string? Name { get; set; }
    public List<TransformStep> Steps { get; set; }
    public Guid Uid { get; set; }
}
