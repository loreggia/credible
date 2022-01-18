using Microsoft.Extensions.Configuration;

namespace Credible.Tests.Common.Logging;

public static class ConfigurationBuilderExtensions
{
    public static IConfigurationBuilder AddLoggingConfiguration(this IConfigurationBuilder builder, LoggingConfigurationProvider configurationProvider)
    {
        return builder.Add(new LoggingConfigurationSource(configurationProvider));
    }
}
