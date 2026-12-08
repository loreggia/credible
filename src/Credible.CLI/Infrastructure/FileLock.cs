namespace Credible.CLI.Infrastructure;

/// <summary>
/// A lock between commands, in this and other processes: a <c>.lock</c> file next to the file it guards, open
/// exclusively while held (on Linux and macOS with <c>flock</c>).
/// </summary>
public static class FileLock
{
    /// <summary>
    /// How long a command waits for another one to release the lock.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Takes the lock of the file, waiting while another command holds it; dispose the result to release it. Fails with
    /// <see cref="Globals.ExitCodes.UnknownError"/> if it's still held after the timeout.
    /// </summary>
    /// <param name="path">The file the lock guards.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <param name="timeout">How long to wait; <see cref="Timeout"/> if null.</param>
    public static async Task<IAsyncDisposable> AcquireAsync(
        string path,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null
    )
    {
        var lockPath = path + ".lock";
        Directory.CreateDirectory(Path.GetDirectoryName(lockPath)!);
        var options = new FileStreamOptions
        {
            Mode = FileMode.OpenOrCreate,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
        };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        var waitUntil = DateTime.UtcNow + (timeout ?? Timeout);
        while (true)
        {
            try
            {
                return new FileStream(lockPath, options);
            }
            catch (IOException ex) when (IsHeldByAnother(ex) && DateTime.UtcNow < waitUntil)
            {
                await Task.Delay(50, cancellationToken);
            }
            catch (IOException ex) when (IsHeldByAnother(ex))
            {
                throw new CliException(
                    Globals.ExitCodes.UnknownError,
                    logMessage: true,
                    $"{path} is in use by another command: try again.",
                    ex
                );
            }
        }
    }

    /// <summary>
    /// Whether the lock file couldn't be opened because another command has it open: on Windows a sharing or lock
    /// violation; on Linux and macOS the <c>flock</c> conflict is a plain <see cref="IOException"/>, while e.g. a
    /// missing directory or a read-only file system is a subclass of it or another exception.
    /// </summary>
    private static bool IsHeldByAnother(IOException ex) =>
        OperatingSystem.IsWindows()
            ? (ex.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation
            : ex.GetType() == typeof(IOException);

    private const int ErrorSharingViolation = 32;

    private const int ErrorLockViolation = 33;
}
