using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace Credible.Tests.Common.Logging;

/// <summary>
/// XUnit test output logger for generic loggers.
/// </summary>
/// <typeparam name="T"></typeparam>
public sealed class XUnitLogger<T> : XUnitLogger, ILogger<T>
{
    /// <inheritdoc />
    public XUnitLogger(ITestOutputHelper testOutputHelper, LoggerExternalScopeProvider scopeProvider)
        : base(testOutputHelper, scopeProvider, typeof(T).FullName ?? typeof(T).ToString())
    {
    }
}

/// <summary>
/// XUnit test output logger.
/// </summary>
public class XUnitLogger : ILogger
{
    private readonly string _categoryName;
    private readonly LoggerExternalScopeProvider _scopeProvider;
    private readonly ITestOutputHelper _testOutputHelper;

    /// <summary>
    /// Creates a new <see cref="XUnitLogger"/> instance.
    /// </summary>
    public XUnitLogger(ITestOutputHelper testOutputHelper, LoggerExternalScopeProvider scopeProvider, string categoryName)
    {
        _testOutputHelper = testOutputHelper;
        _scopeProvider = scopeProvider;
        _categoryName = categoryName;
    }

    /// <summary>
    /// Directly creates a new XUnit logger.
    /// </summary>
    /// <param name="testOutputHelper">The test output helper instance.</param>
    public static ILogger CreateLogger(ITestOutputHelper testOutputHelper) => new XUnitLogger(testOutputHelper, new LoggerExternalScopeProvider(), "");

    /// <summary>
    /// Directly creates a new generic XUnit logger.
    /// </summary>
    /// <param name="testOutputHelper">The test output helper instance.</param>
    public static ILogger<T> CreateLogger<T>(ITestOutputHelper testOutputHelper) => new XUnitLogger<T>(testOutputHelper, new LoggerExternalScopeProvider());

    /// <inheritdoc />
    public IDisposable BeginScope<TState>(TState state) => _scopeProvider.Push(state);

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var sb = new StringBuilder();
        sb.Append(GetLogLevelString(logLevel))
            .Append(" [").Append(_categoryName).Append("] ")
            .Append(formatter(state, exception));

        if (exception != null)
        {
            sb.Append('\n').Append(exception);
        }

        // Append scopes
        _scopeProvider.ForEachScope((scope, scopeState) =>
        {
            scopeState.Append("\n  => ");

            if (scope is IEnumerable<KeyValuePair<string, object?>> dict)
            {
                scopeState.Append(dict.ToLogString());
            }
            else
            {
                scopeState.Append(JsonSerializer.Serialize(scope));
            }
        }, sb);

        _testOutputHelper.WriteLine(sb.ToString());
    }

    private static string GetLogLevelString(LogLevel logLevel)
    {
        return logLevel switch
        {
            LogLevel.Trace => "trce",
            LogLevel.Debug => "dbug",
            LogLevel.Information => "info",
            LogLevel.Warning => "warn",
            LogLevel.Error => "fail",
            LogLevel.Critical => "crit",
            _ => throw new ArgumentOutOfRangeException(nameof(logLevel))
        };
    }
}
