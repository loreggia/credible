using Microsoft.Extensions.Logging;

namespace Credible.Tests.Common.Logging;

public interface ILoggingConfigurationProvider
{
    void ResetLevel(string? category = null);

    void SetLevel(LogLevel level, string? category = null);
}
