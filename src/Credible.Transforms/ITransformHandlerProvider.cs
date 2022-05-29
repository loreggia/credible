namespace Credible.Transforms;

public interface ITransformHandlerProvider
{
    ITransformHandler? Create(string name);
}
