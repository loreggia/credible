namespace Credible.Transforms;

public interface ITransformProcessor
{
    Task<string> ExecuteAsync(Transform transform, string input, CancellationToken cancellationToken = default);
}
