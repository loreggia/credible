using Microsoft.Extensions.Configuration;

namespace Credible.Tests.Common.Logging;

public class LoggingConfigurationSource : IConfigurationSource
{
    private readonly LoggingConfigurationProvider _configurationProvider;

    public LoggingConfigurationSource(LoggingConfigurationProvider configurationProvider)
    {
        _configurationProvider = configurationProvider;
    }

    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return _configurationProvider;
    }
}
