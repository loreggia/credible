using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;
using Spectre.Console;

namespace Credible.CLI.Infrastructure;

public class CustomConsoleFormatter : ConsoleFormatter
{
    public const string FormatterName = "custom";

    public CustomConsoleFormatter()
        : base(FormatterName) { }

    public override void Write<TState>(
        in LogEntry<TState> logEntry,
        IExternalScopeProvider? scopeProvider,
        TextWriter textWriter
    )
    {
        var message = logEntry.Formatter.Invoke(logEntry.State, logEntry.Exception);

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        var console = AnsiConsole.Create(
            new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.Detect,
                ColorSystem = ColorSystemSupport.Detect,
                Out = new AnsiConsoleOutput(textWriter),
            }
        );

        // no line breaks of its own: the terminal wraps, and URLs and paths (e.g. the sign-in URL) stay whole to copy
        console.Profile.Width = int.MaxValue / 2;

        var style = GetStyle(logEntry.LogLevel);

        console.MarkupLine($"[{style}]{Markup.Escape(message)}[/]");

        if (logEntry.Exception is not null)
        {
            console.MarkupLine($"[red]{Markup.Escape(logEntry.Exception.ToString())}[/]");
        }
    }

    private static string GetStyle(LogLevel level) =>
        level switch
        {
            LogLevel.Trace => "grey",
            LogLevel.Debug => "grey",
            // the terminal's own text color, readable on dark and light backgrounds
            LogLevel.Information => "default",
            LogLevel.Warning => "yellow",
            LogLevel.Error => "bold red",
            LogLevel.Critical => "white on red",
            _ => "default",
        };
}

public static class LoggingBuilderExtensions
{
    [UnconditionalSuppressMessage(
        "AotAnalysis",
        "IL2026",
        Justification = "Options are only configured via delegate and not bound from IConfiguration"
    )]
    [UnconditionalSuppressMessage(
        "AotAnalysis",
        "IL3050",
        Justification = "Options are only configured via delegate and not bound from IConfiguration"
    )]
    public static ILoggingBuilder AddCustomConsole(this ILoggingBuilder loggingBuilder)
    {
        return loggingBuilder
            .AddConsole(console =>
            {
                console.FormatterName = CustomConsoleFormatter.FormatterName;
                // stdout is reserved for command output, e.g. the value of `secret get`
                console.LogToStandardErrorThreshold = LogLevel.Trace;
            })
            .AddConsoleFormatter<CustomConsoleFormatter, ConsoleFormatterOptions>();
    }
}
