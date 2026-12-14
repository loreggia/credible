namespace Credible.CLI.Update;

/// <summary>
/// Replaces the CLI's executable with another version, as the install scripts do: the new file is written next to it
/// and renamed over it, so the running CLI and a failed update leave a working executable behind.
/// </summary>
public static class ExecutableReplacer
{
    /// <summary>
    /// The suffix of the replaced executable on Windows, where a running executable can be renamed but not deleted;
    /// it's deleted by the next update or the next run (<see cref="DeleteReplaced"/>).
    /// </summary>
    public const string ReplacedSuffix = ".old";

    /// <summary>
    /// 755, as the install script sets it.
    /// </summary>
    private const UnixFileMode ExecutableMode =
        UnixFileMode.UserRead
        | UnixFileMode.UserWrite
        | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead
        | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead
        | UnixFileMode.OtherExecute;

    private const int MaxAttempts = 10;

    /// <summary>
    /// Checks that the executable's directory can be written to, before anything is downloaded.
    /// </summary>
    /// <param name="path">The executable.</param>
    /// <param name="hint">What to do when it can't, e.g. run it with sudo.</param>
    /// <exception cref="CliException">The directory can't be written to.</exception>
    public static void EnsureWritable(string path, string hint)
    {
        var probePath = GetNewPath(path);
        try
        {
            using (new FileStream(probePath, FileMode.CreateNew, FileAccess.Write)) { }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            throw CannotReplace(path, ex, hint);
        }
        finally
        {
            TryDelete(probePath);
        }
    }

    /// <summary>
    /// Replaces the executable with <paramref name="content"/>.
    /// </summary>
    /// <param name="path">The executable.</param>
    /// <param name="content">The new executable.</param>
    /// <param name="hint">What to do when it can't be replaced, e.g. run it with sudo.</param>
    /// <exception cref="CliException">The directory can't be written to, or the file can't be replaced.</exception>
    public static void Replace(string path, byte[] content, string hint)
    {
        var newPath = GetNewPath(path);
        try
        {
            using (var stream = new FileStream(newPath, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(content);
            }

            if (OperatingSystem.IsWindows())
            {
                ReplaceRenaming(path, newPath);
            }
            else
            {
                // explicitly, as the mode of a new file is reduced by the umask (e.g. 077 for root on hardened systems)
                File.SetUnixFileMode(newPath, ExecutableMode);
                // rename(2) replaces the file at once; the running process keeps its own
                Retry(() => File.Move(newPath, path, overwrite: true));
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            throw CannotReplace(path, ex, hint);
        }
        finally
        {
            TryDelete(newPath);
        }
    }

    /// <summary>
    /// Deletes the executables updates on Windows renamed, if they're still there and no longer run. Does nothing
    /// elsewhere, where the executable is replaced without renaming it.
    /// </summary>
    public static void DeleteReplaced(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(path)!;
            var name = Path.GetFileName(path);
            foreach (var replaced in Directory.EnumerateFiles(directory, $"{name}*{ReplacedSuffix}"))
            {
                var replacedName = Path.GetFileName(replaced);
                // credible.exe.old, or credible.exe.<id>.old when that one still ran
                if (replacedName == name + ReplacedSuffix || IsUniqueReplacedName(name, replacedName))
                {
                    TryDelete(replaced);
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // the next run tries again
        }
    }

    private static string GetNewPath(string path) =>
        Path.Combine(Path.GetDirectoryName(path)!, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.new");

    private static void ReplaceRenaming(string path, string newPath)
    {
        var replacedPath = path + ReplacedSuffix;
        // left by an earlier update; while that executable still runs (e.g. `credible run`), it can't be deleted
        TryDelete(replacedPath);
        if (File.Exists(replacedPath))
        {
            replacedPath = $"{path}.{Guid.NewGuid():N}{ReplacedSuffix}";
        }

        Retry(() => File.Move(path, replacedPath));
        try
        {
            Retry(() => File.Move(newPath, path));
        }
        catch (Exception ex)
        {
            try
            {
                File.Move(replacedPath, path);
            }
            catch (Exception rollbackEx)
            {
                throw new IOException(
                    $"{ex.Message} The previous executable couldn't be put back either ({rollbackEx.Message}): "
                        + $"rename {replacedPath} to {Path.GetFileName(path)}.",
                    ex
                );
            }

            throw;
        }
    }

    private static bool IsUniqueReplacedName(string name, string replacedName)
    {
        // <name>.<32 hex digits>.old
        if (
            replacedName.Length != name.Length + 1 + 32 + ReplacedSuffix.Length
            || !replacedName.StartsWith(name + ".", StringComparison.Ordinal)
        )
        {
            return false;
        }

        return replacedName[(name.Length + 1)..^ReplacedSuffix.Length].All(char.IsAsciiHexDigitLower);
    }

    /// <summary>
    /// Retries for a moment while another process (e.g. a virus scanner) has the file open.
    /// </summary>
    private static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MaxAttempts)
            {
                Thread.Sleep(50 * attempt);
            }
        }
    }

    private static CliException CannotReplace(string path, Exception ex, string hint) =>
        new(Globals.ExitCodes.UpdateFailed, logMessage: true, $"Can't replace {path}: {ex.Message} {hint}", ex);

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // still in use, or not ours to delete: the next run tries again
        }
    }
}
