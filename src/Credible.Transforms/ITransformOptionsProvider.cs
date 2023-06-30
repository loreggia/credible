namespace Credible.Transforms;

public interface ITransformOptionsProvider
{
    object? Create(string transformType, IDictionary<string, string?>? options);
}
