using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.CLI.Infrastructure;

public static class ServiceProviderExtensions
{
    public static Func<ParseResult, CancellationToken, Task<int>> GetCommandAction<TAction>(
        this IServiceProvider serviceProvider
    )
        where TAction : AsynchronousCommandLineAction
    {
        return (parseResult, ct) =>
        {
            // delay service resolution until the action gets invoked
            TAction action;
            try
            {
                action = serviceProvider.GetRequiredService<TAction>();
            }
            catch (CliException ex)
            {
                // e.g. no server URL, found while creating the action's API client
                if (ex.LogMessage && !string.IsNullOrEmpty(ex.Message))
                {
                    serviceProvider.GetRequiredService<ILogger<TAction>>().LogError("{error}", ex.Message);
                }

                return Task.FromResult(ex.ExitCode);
            }

            return action.InvokeAsync(parseResult, ct);
        };
    }

    public static void UpdateConfiguration(this IServiceProvider serviceProvider, string? value, string section)
    {
        var configurationManager = serviceProvider.GetRequiredService<IConfigurationManager>();
        configurationManager[section] = value;
    }
}
