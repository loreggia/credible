namespace Credible.Transforms;

public class TransformStep
{
    public TransformStep(Guid? uid, string? name)
    {
        Uid = uid;
        Name = name;
    }

    public ITransformHandler? Handler { get; set; }
    public string? Name { get; set; }
    public object? Options { get; set; }
    public Guid? Uid { get; }
}
