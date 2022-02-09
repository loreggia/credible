namespace Credible.CLI;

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
