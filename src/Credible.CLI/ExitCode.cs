namespace Credible.CLI;

public enum ExitCode
{
    Success = 0,
    UnknownError = 1,
    ConnectionFailed = 10,
    AuthenticationFailed = 11,
    FileNotFound = 20
}
