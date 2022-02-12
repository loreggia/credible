using Serilog;
using Serilog.Events;

namespace Credible.CLI.Infrastructure;

public static class LoggerConfigurationExtensions
{
    public static LoggerConfiguration ConfigureStartupLogger(this LoggerConfiguration config)
    {
        return config
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.Console();
    }
}
