using System.CommandLine.Hosting;
using Duende.IdentityModel.Client;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Credible.CLI.Infrastructure;

public static class HostBuilderExtensions
{
    public static IHostBuilder UseCommandHandlers(this IHostBuilder builder)
    {
        var commands = typeof(Program)
            .Assembly
            .GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ICommandHandler).IsAssignableFrom(t))
            .Select(t =>
            {
                var handlerInterface = Array.Find(t.GetInterfaces(), i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommandHandler<>));
                return new { HandlerType = t, CommandType = handlerInterface?.GenericTypeArguments[0] };
            })
            .Where(x => x.CommandType != null);
        foreach (var command in commands)
        {
            builder = builder.UseCommandHandler(command.CommandType, command.HandlerType);
        }

        return builder;
    }

    public static IHostBuilder UseSerilog(this IHostBuilder builder)
    {
        return builder.UseSerilog((ctx, config) =>
        {
            config
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("System", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Destructure
                    .ByTransforming<HttpResponseMessage>(m => new { m.StatusCode, m.ReasonPhrase, m.Headers, m.RequestMessage?.RequestUri })
                .Destructure
                    .ByTransformingWhere<ProtocolResponse>(x => typeof(ProtocolResponse).IsAssignableFrom(x), r => new { r.HttpStatusCode, r.HttpErrorReason, r.Error, r.ErrorType })
                .WriteTo.Console()
                .WriteTo.File(new CompactJsonFormatter(), "logs/Credible.CLI.log");

            var verbose = ctx
                .GetInvocationContext()
                .ParseResult
                .GetValueForOption(VerboseOption.Instance);

            if (verbose)
            {
                config.MinimumLevel.Debug();
                config.MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information);
            }
        }, true);
    }
}
