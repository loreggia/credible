using Credible.Transforms.Configuration;
using Credible.Transforms.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Credible.Transforms.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTransforms(
        this IServiceCollection services,
        Action<TransformOptions>? configureOptions = null
    )
    {
        services
            .AddOptions<TransformOptions>()
            .Configure(options =>
            {
                options.Definitions.Add(
                    new TransformHandlerDefinition(HandlerNames.Json, typeof(JsonTransformHandler))
                );
                options.Definitions.Add(
                    new TransformHandlerDefinition(HandlerNames.Text, typeof(TextTransformHandler))
                );
                options.Definitions.Add(new TransformHandlerDefinition(HandlerNames.Xml, typeof(XmlTransformHandler)));
                options.Definitions.Add(
                    new TransformHandlerDefinition(HandlerNames.KeyValue, typeof(KeyValueTransformHandler))
                );
                configureOptions?.Invoke(options);
            })
            .ValidateDataAnnotations()
            .Validate(
                options =>
                    options.Definitions.All(d => d.Type.Value?.IsAssignableTo(typeof(ITransformHandler)) == true),
                "Every transform handler definition needs a type that can be loaded and implements ITransformHandler."
            )
            .Validate(
                options =>
                    options.Definitions.DistinctBy(d => d.Name, StringComparer.InvariantCultureIgnoreCase).Count()
                    == options.Definitions.Count,
                "Transform handler names must be unique."
            )
            .ValidateOnStart();

        // the handlers themselves are created by the TransformHandlerProvider from the definitions, so a handler only
        // needs to be registered here to give it a different lifetime or a factory

        services.TryAddSingleton<ITransformHandlerProvider, TransformHandlerProvider>();
        services.TryAddSingleton<ITransformProcessor, TransformProcessor>();
        services.TryAddSingleton<ITransformFactory, TransformFactory>();
        services.TryAddSingleton<ITransformOptionsProvider, TransformOptionsProvider>();

        return services;
    }
}
