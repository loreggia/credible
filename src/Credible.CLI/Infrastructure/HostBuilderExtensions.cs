using System.CommandLine.Hosting;
using Microsoft.Extensions.Hosting;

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
}
