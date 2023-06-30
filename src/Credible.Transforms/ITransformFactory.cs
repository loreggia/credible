namespace Credible.Transforms;

public record TransformStepDefinition(Guid? Uid, string? Name, string Type, IDictionary<string, string?>? Options);

public interface ITransformFactory
{
    Transform Create(Guid? uid, string? name, IEnumerable<TransformStepDefinition> stepDefinitions);
}
