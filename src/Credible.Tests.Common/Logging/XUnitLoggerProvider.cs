using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace Credible.Tests.Common.Logging;

/// <summary>
/// A logger provider for XUnit test logging.
/// </summary>
public sealed class XUnitLoggerProvider : ILoggerProvider
{
    private readonly LoggerExternalScopeProvider _scopeProvider = new();
    private readonly ITestOutputHelper _testOutputHelper;

    /// <summary>
    /// Creates a new instance of the <see cref="XUnitLoggerProvider"/> class.
    /// </summary>
    /// <param name="testOutputHelper">The XUnit test output helper.</param>
    public XUnitLoggerProvider(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new XUnitLogger(_testOutputHelper, _scopeProvider, categoryName);
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
