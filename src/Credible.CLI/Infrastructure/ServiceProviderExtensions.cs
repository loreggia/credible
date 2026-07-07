using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.CLI.Infrastructure;

public static class ServiceProviderExtensions
{
    public static Func<ParseResult, CancellationToken, Task<int>> GetCommandAction<TAction>(this IServiceProvider serviceProvider)
        where TAction : AsynchronousCommandLineAction
    {
        var action = serviceProvider.GetRequiredService<TAction>();
        return action.InvokeAsync;
    }

    public static void UpdateConfiguration(this IServiceProvider serviceProvider, string? value, string section)
    {
        var configurationManager = serviceProvider.GetRequiredService<IConfigurationManager>();
        configurationManager[section] = value;
    }
}
