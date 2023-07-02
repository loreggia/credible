using System.ComponentModel;
using System.Reflection;

namespace Credible.Transforms;

public class TransformOptionsProvider : ITransformOptionsProvider
{
    private readonly ITransformHandlerProvider _handlerProvider;

    public TransformOptionsProvider(ITransformHandlerProvider handlerProvider)
    {
        _handlerProvider = handlerProvider;
    }

    public object? Create(string transformType, IDictionary<string, string?>? options)
    {
        var definition = _handlerProvider
            .Definitions
            .FirstOrDefault(d => string.Equals(d.Name, transformType, StringComparison.InvariantCultureIgnoreCase));

        if (definition == null)
        {
            throw new NotSupportedException($"Invalid transform handler type '{transformType}'.");
        }

        var optionsType = definition.OptionsType.Value;
        if (optionsType == null)
        {
            return null;
        }

        var result = Activator.CreateInstance(optionsType);

        if (options == null)
        {
            return result;
        }

        foreach (var option in options)
        {
            if (option.Value == null)
            {
                continue;
            }

            var property = optionsType.GetProperty(option.Key, BindingFlags.Public | BindingFlags.Instance);
            if (property == null)
            {
                continue;
            }

            var converter = TypeDescriptor.GetConverter(property.PropertyType);
            if (converter.CanConvertFrom(typeof(string)))
            {
                var value = converter.ConvertFrom(option.Value);
                property.SetValue(result, value);
            }
        }

        return result;
    }
}
