using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace Credible.Tests.Common.Logging;

/// <summary>
/// Provides extension methods for registering test logging.
/// </summary>
public static class LoggingBuilderExtensions
{
    /// <summary>
    /// Adds a logging provider that writes log messages to the specified XUnit <see cref="ITestOutputHelper"/>.
    /// </summary>
    /// <param name="builder">The logging builder.</param>
    /// <param name="testOutputHelper">The XUnit test output helper.</param>
    public static ILoggingBuilder AddXUnit(this ILoggingBuilder builder, ITestOutputHelper testOutputHelper)
    {
        return builder.AddProvider(new XUnitLoggerProvider(testOutputHelper)).SetMinimumLevel(LogLevel.Debug);
    }
}
