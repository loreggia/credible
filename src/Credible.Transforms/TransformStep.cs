namespace Credible.Transforms;

public class TransformStep
{
    public TransformStep(Guid uid)
    {
        Uid = uid;
    }

    public ITransformHandler? Handler { get; set; }
    public string? Name { get; set; }
    public object? Options { get; set; }
    public Guid Uid { get; set; }
}
