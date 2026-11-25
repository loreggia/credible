namespace Credible.CLI;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Roslynator",
    "RCS1194:Implement exception constructors.",
    Justification = "Return code is the only required information."
)]
public class CliException : Exception
{
    public CliException(int exitCode, bool logMessage = false, string? message = null, Exception? innerException = null)
        : base(message, innerException)
    {
        ExitCode = exitCode;
        LogMessage = logMessage;
    }

    public int ExitCode { get; }
    public bool LogMessage { get; }
}
