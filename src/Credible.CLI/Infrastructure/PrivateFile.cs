namespace Credible.CLI.Infrastructure;

/// <summary>
/// Writes files with secrets: completely or not at all, and on Linux and macOS only readable by the current user.
/// </summary>
public static class PrivateFile
{
    /// <summary>
    /// Reads the file, sharing it with other commands. On Windows a file that's open can't be replaced, so a command
    /// writing it meanwhile retries (<see cref="WriteAsync"/>).
    /// </summary>
    /// <exception cref="FileNotFoundException">There's no such file.</exception>
    public static byte[] ReadAllBytes(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    /// Replaces the file with the content, creating its directory if needed.
    /// </summary>
    public static async Task WriteAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // written next to the file first, so it's never left half written
        var partialPath = $"{path}.{Guid.NewGuid():N}.partial";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            await using (var stream = new FileStream(partialPath, options))
            {
                await stream.WriteAsync(content, cancellationToken);
            }

            await MoveAsync(partialPath, path, cancellationToken);
        }
        finally
        {
            if (File.Exists(partialPath))
            {
                File.Delete(partialPath);
            }
        }
    }

    /// <summary>
    /// Replaces the file, retrying for a moment while another process has it open (on Windows, a reader that doesn't
    /// share it for deletion, or a virus scanner).
    /// </summary>
    private static async Task MoveAsync(string source, string destination, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 10)
            {
                await Task.Delay(50 * attempt, cancellationToken);
            }
        }
    }
}
