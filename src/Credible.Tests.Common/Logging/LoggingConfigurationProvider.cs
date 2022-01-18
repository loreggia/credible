using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Credible.Tests.Common.Logging;

public class LoggingConfigurationProvider : ConfigurationProvider, ILoggingConfigurationProvider
{
    public void ResetLevel(string? category = null)
    {
        var path = ConfigurationPath.Combine("Logging", "LogLevel", category?.Trim() ?? "Default");
        if (Data.Remove(path))
        {
            OnReload();
        }
    }

    public void SetLevel(LogLevel level, string? category = null)
    {
        var path = ConfigurationPath.Combine("Logging", "LogLevel", category?.Trim() ?? "Default");
        Data[path] = Enum.GetName(level);
        OnReload();
    }
}
