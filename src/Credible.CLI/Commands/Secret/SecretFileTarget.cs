using Credible.CLI.Api;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Picks where to write the file of a file secret, for <see cref="GetSecretFileCommand"/>.
/// </summary>
public static class SecretFileTarget
{
    /// <summary>
    /// The <c>--out</c> value that writes the file to stdout.
    /// </summary>
    public const string StandardOutput = "-";

    /// <summary>
    /// The path to write the file to: <paramref name="outPath"/> itself, or the file's name inside it when it is a
    /// directory (an existing one, or one ending with a directory separator), or in the current directory when no
    /// path is given.
    /// </summary>
    public static string GetOutputPath(string fileName, string? outPath, string currentDirectory)
    {
        // the name comes from the server: never let it point outside the target directory
        var safeName = Path.GetFileName(fileName);
        if (safeName.Length == 0 || safeName is "." or "..")
        {
            throw new ArgumentException($"'{fileName}' is not a valid file name.", nameof(fileName));
        }

        if (string.IsNullOrEmpty(outPath))
        {
            return Path.Combine(currentDirectory, safeName);
        }

        var fullPath = Path.GetFullPath(outPath, currentDirectory);

        var isDirectory =
            Directory.Exists(fullPath)
            || outPath.EndsWith(Path.DirectorySeparatorChar)
            || outPath.EndsWith(Path.AltDirectorySeparatorChar);

        return isDirectory ? Path.Combine(fullPath, safeName) : fullPath;
    }

    /// <summary>
    /// Downloads the file of a file secret to the path, creating its directory. It's downloaded next to the path
    /// first, so a failed download doesn't leave a broken or truncated file.
    /// </summary>
    public static async Task DownloadAsync(
        IApiClient apiClient,
        Guid secretUid,
        string? environment,
        int? version,
        string targetPath,
        CancellationToken ct
    )
    {
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

        var partialPath = $"{targetPath}.{Guid.NewGuid():N}.partial";
        try
        {
            await using (var stream = new FileStream(partialPath, FileMode.CreateNew, FileAccess.Write))
            {
                await apiClient.DownloadSecretFileAsync(secretUid, environment, version, stream, ct);
            }

            File.Move(partialPath, targetPath, overwrite: true);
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
