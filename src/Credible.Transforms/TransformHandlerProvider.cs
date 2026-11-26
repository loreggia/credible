using System.Collections.Concurrent;
using Credible.Transforms.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Credible.Transforms;

/// <summary>
/// Creates the transform handlers from the <see cref="TransformOptions.Definitions"/>. A handler is taken from the
/// service provider if it's registered there, otherwise it's created once with its constructor dependencies resolved
/// from the service provider, and reused (handlers must be thread-safe).
/// </summary>
public class TransformHandlerProvider : ITransformHandlerProvider
{
    private readonly ConcurrentDictionary<Type, ITransformHandler> _created = new();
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

        if (_serviceProvider.GetService(definition.Type.Value) is ITransformHandler registered)
        {
            return registered;
        }

        return _created.GetOrAdd(definition.Type.Value, type =>
            (ITransformHandler)ActivatorUtilities.CreateInstance(_serviceProvider, type)
        );
    }
}
