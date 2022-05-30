namespace Credible.Transforms;

public class Transform
{
    public Transform(Guid uid, string? name, params TransformStep[] steps)
    {
        Uid = uid;
        Name = name;
        Steps = new List<TransformStep>(steps);
    }

    public string? Input { get; set; }
    public string? Name { get; set; }
    public List<TransformStep> Steps { get; }
    public Guid Uid { get; }
}
