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
    /// Whether stdin comes from a file or a pipe instead of a terminal, so nobody can answer a question.
    /// </summary>
    bool IsInputRedirected { get; }

    /// <summary>
    /// The stream of command input, e.g. a secret's value for <c>secret set --stdin</c>, or the answer to a question.
    /// </summary>
    Stream OpenStandardInput();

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

    public bool IsInputRedirected => Console.IsInputRedirected;

    public Stream OpenStandardInput() => Console.OpenStandardInput();

    public Stream OpenStandardOutput() => Console.OpenStandardOutput();
}
