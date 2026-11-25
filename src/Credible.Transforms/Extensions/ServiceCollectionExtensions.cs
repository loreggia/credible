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
                configureOptions?.Invoke(options);
            })
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // TODO dynamic registrations
        services.AddSingleton<JsonTransformHandler>();
        services.AddSingleton<TextTransformHandler>();

        services.TryAddSingleton<ITransformHandlerProvider, TransformHandlerProvider>();
        services.TryAddSingleton<ITransformProcessor, TransformProcessor>();
        services.TryAddSingleton<ITransformFactory, TransformFactory>();
        services.TryAddSingleton<ITransformOptionsProvider, TransformOptionsProvider>();

        return services;
    }
}
