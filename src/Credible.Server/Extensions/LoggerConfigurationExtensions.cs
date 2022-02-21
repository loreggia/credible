using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace Credible.Server.Extensions
{
    public static class LoggerConfigurationExtensions
    {
        public static LoggerConfiguration ConfigureDefault(this LoggerConfiguration config)
        {
            return config
                .MinimumLevel.Warning()
                .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                .Enrich.FromLogContext()
                .WriteTo.Console()
                .WriteTo.File(new CompactJsonFormatter(), Path.Combine("logs", "log.txt"));
        }
    }
}
