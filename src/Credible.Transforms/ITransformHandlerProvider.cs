using Credible.Transforms.Configuration;

namespace Credible.Transforms;

public interface ITransformHandlerProvider
{
    IReadOnlyCollection<TransformHandlerDefinition> Definitions { get; }

    ITransformHandler? Create(string name);
}
