namespace Credible.CLI.Infrastructure;

/// <summary>
/// The process environment the commands write to, so tests can replace it.
/// </summary>
public interface ICliEnvironment
{
    string CurrentDirectory { get; }

    string? GetEnvironmentVariable(string name);

    /// <summary>
    /// Whether stderr goes to a file or a pipe instead of a terminal.
    /// </summary>
    bool IsErrorRedirected { get; }

    /// <summary>
    /// The stream for command output (the secret, a downloaded file); logs go to stderr.
    /// </summary>
    Stream OpenStandardOutput();
}

public sealed class CliEnvironment : ICliEnvironment
{
    public string CurrentDirectory => Environment.CurrentDirectory;

    public string? GetEnvironmentVariable(string name) => Environment.GetEnvironmentVariable(name);

    public bool IsErrorRedirected => Console.IsErrorRedirected;

    public Stream OpenStandardOutput() => Console.OpenStandardOutput();
}
