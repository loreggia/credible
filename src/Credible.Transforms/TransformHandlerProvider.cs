using Credible.Transforms.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Credible.Transforms;

public class TransformHandlerProvider : ITransformHandlerProvider
{
    private readonly Dictionary<string, TransformHandlerDefinition> _definitions;
    private readonly ILogger<TransformHandlerProvider> _logger;
    private readonly IServiceProvider _serviceProvider;

    public TransformHandlerProvider(
        IOptions<TransformOptions> options,
        IServiceProvider serviceProvider,
        ILogger<TransformHandlerProvider> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _definitions = options.Value.Definitions.ToDictionary(d => d.Name, StringComparer.InvariantCultureIgnoreCase);
    }

    public IReadOnlyCollection<TransformHandlerDefinition> Definitions => _definitions.Values;

    public ITransformHandler? Create(string name)
    {
        if (!_definitions.TryGetValue(name, out var definition))
        {
            _logger.LogWarning("Handler type '{type}' is not registered.", name);
            return null;
        }

        if (definition.Type.Value == null)
        {
            _logger.LogError("Could not load type '{type}' for handler '{handler}'.", definition.TypeName, name);
            return null;
        }

        return _serviceProvider.GetService(definition.Type.Value) as ITransformHandler;
    }
}
