using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using Credible.Transforms;

namespace Credible.Server.Features.Transforms;

public static class Shared
{
    public static Dictionary<string, string?>? DeserializeOptions(string? options)
    {
        if (options == null)
        {
            return null;
        }

        return JsonSerializer.Deserialize<Dictionary<string, string?>?>(options);
    }

    public static object? ParseOptions(ITransformHandlerProvider _transformHandlerProvider, ILogger _logger, string type, IDictionary<string, string?>? options)
    {
        if (options == null)
        {
            return null;
        }

        var handlerDefinition = _transformHandlerProvider.Definitions.FirstOrDefault(d => d.Name == type)
            ?? throw new NotSupportedException($"Invalid transform handler type '{type}'.");

        var optionsType = handlerDefinition.OptionsType.Value;

        if (optionsType == null)
        {
            return null;
        }

        var optionsInstance = Activator.CreateInstance(optionsType);
        foreach (var optionProperty in optionsType.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (!options.TryGetValue(optionProperty.Name, out var value))
            {
                continue;
            }

            var propType = optionProperty.PropertyType;
            var converter = TypeDescriptor.GetConverter(propType);
            try
            {
                var propertyValue = converter.ConvertFrom(value ?? string.Empty);
                optionProperty.SetValue(optionsInstance, propertyValue);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not set the option value '{value}' to target property '{property}' of type {propertyType}.", value, optionProperty.Name, propType);
            }
        }

        return optionsInstance;
    }

    public static string? SerializeOptions(IDictionary<string, string?>? options)
    {
        if (options == null)
        {
            return null;
        }

        return JsonSerializer.Serialize(options);
    }
}
