using Credible.Transforms.Configuration;
using Credible.Transforms.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Credible.Transforms.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTransforms(this IServiceCollection services, Action<TransformOptions>? configureOptions = null)
    {
        services.AddOptions<TransformOptions>()
            .Configure(options =>
            {
                options.Definitions.Add(new TransformHandlerDefinition(HandlerNames.Json, typeof(JsonTransformHandler)));
                options.Definitions.Add(new TransformHandlerDefinition(HandlerNames.Text, typeof(TextTransformHandler)));
                configureOptions?.Invoke(options);
            })
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddScoped<ITransformHandlerProvider, TransformHandlerProvider>();

        return services;
    }
}
