namespace Credible.CLI;

[System.Diagnostics.CodeAnalysis.SuppressMessage("Roslynator", "RCS1194:Implement exception constructors.", Justification = "Return code is the only required information.")]
public class CliException : Exception
{
    public CliException(ReturnCode returnCode, bool logMessage = false, string? message = null, Exception? innerException = null)
        : base(message, innerException)
    {
        ReturnCode = returnCode;
        LogMessage = logMessage;
    }

    public bool LogMessage { get; }
    public ReturnCode ReturnCode { get; }
}
