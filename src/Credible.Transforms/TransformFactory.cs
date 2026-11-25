namespace Credible.Transforms;

public class TransformFactory : ITransformFactory
{
    private readonly ITransformHandlerProvider _handlerProvider;
    private readonly ITransformOptionsProvider _optionsProvider;

    public TransformFactory(ITransformHandlerProvider handlerProvider, ITransformOptionsProvider optionsProvider)
    {
        _handlerProvider = handlerProvider;
        _optionsProvider = optionsProvider;
    }

    public Transform Create(Guid? uid, string? name, IEnumerable<TransformStepDefinition> stepDefinitions)
    {
        var steps = stepDefinitions
            .Select(s => new TransformStep(s.Uid, s.Name)
            {
                Handler = _handlerProvider.Create(s.Type),
                Options = _optionsProvider.Create(s.Type, s.Options),
            })
            .ToArray();

        return new Transform(uid, name, steps);
    }
}
