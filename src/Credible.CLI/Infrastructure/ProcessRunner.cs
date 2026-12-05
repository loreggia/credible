using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// Starts the command of <c>run</c>, so tests can replace it.
/// </summary>
public interface IProcessRunner
{
    /// <summary>
    /// Runs the command with the extra environment variables, with the CLI's stdin, stdout and stderr, and returns its
    /// exit code. A command that can't be started fails with <see cref="Globals.ExitCodes.CommandNotStarted"/>.
    /// </summary>
    /// <param name="command">The command and its arguments.</param>
    /// <param name="environment">The variables added to the CLI's environment.</param>
    /// <param name="workingDirectory">The command's working directory.</param>
    Task<int> RunAsync(
        IReadOnlyList<string> command,
        IReadOnlyDictionary<string, string> environment,
        string workingDirectory
    );
}

public sealed partial class ProcessRunner : IProcessRunner
{
    private const int SigPipe = 13;
    private const int SigTerm = 15;
    private const nint SigDfl = 0;
    private const nint SigErr = -1;

    private readonly ILogger<ProcessRunner> _logger;

    public ProcessRunner(ILogger<ProcessRunner> logger)
    {
        _logger = logger;
    }

    public async Task<int> RunAsync(
        IReadOnlyList<string> command,
        IReadOnlyDictionary<string, string> environment,
        string workingDirectory
    )
    {
        var startInfo = new ProcessStartInfo(ResolveExecutable(command[0]))
        {
            UseShellExecute = false,
            WorkingDirectory = workingDirectory,
        };
        foreach (var argument in command.Skip(1))
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            startInfo.Environment[name] = value;
        }

        using var process = new Process { StartInfo = startInfo };

        // Ctrl+C reaches the command too (it's in the same process group): let it decide when to stop, and wait for it
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, context => context.Cancel = true);
        using var quit = OperatingSystem.IsWindows()
            ? null
            : PosixSignalRegistration.Create(PosixSignal.SIGQUIT, context => context.Cancel = true);
        // a termination (e.g. a cancelled CI job) is passed on, since only the CLI gets it
        using var terminate = OperatingSystem.IsWindows()
            ? null
            : PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
            {
                context.Cancel = true;
                try
                {
                    if (!process.HasExited)
                    {
                        _ = Kill(process.Id, SigTerm);
                    }
                }
                catch (InvalidOperationException)
                {
                    // not started, or already gone
                }
            });

        try
        {
            StartWithDefaultSigPipe(process);
        }
        catch (Win32Exception ex)
        {
            _logger.LogError("The command '{command}' could not be started: {error}", command[0], ex.Message);
            throw new CliException(Globals.ExitCodes.CommandNotStarted);
        }

        _logger.LogDebug("Started '{command}' (process {id}).", command[0], process.Id);
        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    /// <summary>
    /// Starts the process with the default handling of SIGPIPE. .NET ignores SIGPIPE, and a started process inherits
    /// that, so e.g. <c>yes | head -1</c> in the command would fail with "Broken pipe" instead of ending quietly. The
    /// CLI handles SIGPIPE by default only while it starts the process.
    /// </summary>
    private static void StartWithDefaultSigPipe(Process process)
    {
        if (OperatingSystem.IsWindows())
        {
            process.Start();
            return;
        }

        var previous = Signal(SigPipe, SigDfl);
        try
        {
            process.Start();
        }
        finally
        {
            if (previous != SigErr)
            {
                _ = Signal(SigPipe, previous);
            }
        }
    }

    /// <summary>
    /// Finds a command on Windows like the shell does, with the extensions of PATHEXT, so e.g. <c>npm</c> runs
    /// <c>npm.cmd</c>; elsewhere the command is found by the process start itself.
    /// </summary>
    private static string ResolveExecutable(string command)
    {
        if (!OperatingSystem.IsWindows() || Path.IsPathRooted(command) || command.IndexOfAny(['/', '\\']) >= 0)
        {
            return command;
        }

        var extensions = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        var candidates =
            Path.HasExtension(command)
            && extensions.Contains(Path.GetExtension(command), StringComparer.OrdinalIgnoreCase)
                ? [command]
                : extensions.Select(e => command + e).ToList();

        var directories = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Prepend(Environment.CurrentDirectory);

        foreach (var directory in directories)
        {
            foreach (var candidate in candidates)
            {
                var path = Path.Combine(directory, candidate);
                if (File.Exists(path))
                {
                    return path;
                }
            }
        }

        return command;
    }

    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static partial int Kill(int pid, int signal);

    [LibraryImport("libc", EntryPoint = "signal")]
    private static partial nint Signal(int signal, nint handler);
}
