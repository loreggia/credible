using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Picks the secret file to download and where to write it, for <see cref="GetSecretFileCommand"/>.
/// </summary>
public static class SecretFileTarget
{
    /// <summary>
    /// The <c>--out</c> value that writes the file to stdout.
    /// </summary>
    public const string StandardOutput = "-";

    /// <summary>
    /// Finds the file by name (ignoring case), or the only file of the secret when no name is given.
    /// </summary>
    /// <returns>The file, or <c>null</c> with an error message.</returns>
    public static SecretFile? SelectFile(IReadOnlyList<SecretFile> files, string? name, out string? error)
    {
        error = null;

        if (name is not null)
        {
            var file = files.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
            if (file is null)
            {
                error =
                    files.Count == 0
                        ? $"The secret has no file '{name}', it has no files."
                        : $"The secret has no file '{name}', its files are: {string.Join(", ", files.Select(f => f.Name))}.";
            }
            return file;
        }

        switch (files.Count)
        {
            case 1:
                return files[0];
            case 0:
                error = "The secret has no files.";
                return null;
            default:
                error =
                    $"The secret has {files.Count} files, choose one with --file: {string.Join(", ", files.Select(f => f.Name))}.";
                return null;
        }
    }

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
}
