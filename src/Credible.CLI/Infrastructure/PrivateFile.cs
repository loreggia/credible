namespace Credible.CLI.Infrastructure;

/// <summary>
/// Writes files with secrets: completely or not at all, and on Linux and macOS only readable by the current user.
/// </summary>
public static class PrivateFile
{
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

            File.Move(partialPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(partialPath))
            {
                File.Delete(partialPath);
            }
        }
    }
}
