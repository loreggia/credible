namespace Credible.CLI.Infrastructure;

/// <summary>
/// The process environment the commands write to, so tests can replace it.
/// </summary>
public interface ICliEnvironment
{
    string CurrentDirectory { get; }

    string? GetEnvironmentVariable(string name);

    /// <summary>
    /// The stream for command output (the secret, a downloaded file); logs go to stderr.
    /// </summary>
    Stream OpenStandardOutput();

    void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target);
}

public sealed class CliEnvironment : ICliEnvironment
{
    public string CurrentDirectory => Environment.CurrentDirectory;

    public string? GetEnvironmentVariable(string name) => Environment.GetEnvironmentVariable(name);

    public Stream OpenStandardOutput() => Console.OpenStandardOutput();

    public void SetEnvironmentVariable(string name, string? value, EnvironmentVariableTarget target) =>
        Environment.SetEnvironmentVariable(name, value, target);
}
