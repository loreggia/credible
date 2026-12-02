using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Credible.Server.Infrastructure.Transport;

public static class TransportServiceCollectionExtensions
{
    /// <summary>
    /// Adds the transport encryption of sensitive values (see <see cref="Credible.Shared.Transport.TransportProtocol"/>):
    /// the session tickets, the middleware that reads them (<see cref="TransportSessionMiddleware"/>, added to the
    /// pipeline separately) and the filter that refuses plain sensitive values in
    /// <see cref="TransportEncryptionMode.Required"/> mode.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddCredibleTransportEncryption(this IServiceCollection services)
    {
        services
            .AddOptions<TransportEncryptionOptions>()
            .BindConfiguration(TransportEncryptionOptions.Section)
            .PostConfigure<IHostEnvironment>(
                (options, environment) =>
                    options.Mode ??= environment.IsDevelopment()
                        ? TransportEncryptionMode.Optional
                        : TransportEncryptionMode.Required
            )
            // binds on start, so an invalid mode stops the server
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<TransportSessions>();
        services.AddSingleton<TransportSessionMiddleware>();
        services.AddSingleton<SensitiveDataFilter>();
        services.Configure<MvcOptions>(options => options.Filters.AddService<SensitiveDataFilter>());

        return services;
    }
}
