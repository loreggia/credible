using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Credible.CLI.Update;

/// <summary>
/// The release archive of a runtime (<c>credible-cli-&lt;rid&gt;.tar.gz</c>, <c>credible-cli-win-x64.zip</c>), which
/// holds only the executable, and the release's <c>checksums.txt</c> (SHA-256 of every archive).
/// </summary>
public static class ReleaseArchive
{
    public const string ChecksumsFileName = "checksums.txt";

    public static string GetFileName(string runtimeIdentifier) =>
        IsWindows(runtimeIdentifier)
            ? $"credible-cli-{runtimeIdentifier}.zip"
            : $"credible-cli-{runtimeIdentifier}.tar.gz";

    public static string GetExecutableName(string runtimeIdentifier) =>
        IsWindows(runtimeIdentifier) ? "credible.exe" : "credible";

    /// <summary>
    /// Checks the archive against its line in <c>checksums.txt</c> (<c>&lt;sha256&gt;  &lt;file&gt;</c>, as
    /// <c>sha256sum</c> writes it).
    /// </summary>
    /// <exception cref="CliException">There's no line for the archive, or its checksum doesn't match.</exception>
    public static void VerifyChecksum(byte[] archive, string fileName, byte[] checksums)
    {
        string? expected = null;
        foreach (var line in Encoding.UTF8.GetString(checksums).Split('\n'))
        {
            var parts = line.Trim().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            // "*" marks a file hashed in binary mode
            if (parts.Length == 2 && parts[1].TrimStart('*') == fileName)
            {
                expected = parts[0];
                break;
            }
        }

        if (expected == null)
        {
            throw new CliException(
                Globals.ExitCodes.UpdateFailed,
                logMessage: true,
                $"{ChecksumsFileName} has no entry for {fileName}."
            );
        }

        var actual = Convert.ToHexStringLower(SHA256.HashData(archive));
        if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new CliException(
                Globals.ExitCodes.UpdateFailed,
                logMessage: true,
                $"The checksum of {fileName} doesn't match (expected {expected}, got {actual}): nothing was changed."
            );
        }
    }

    /// <summary>
    /// The executable in the archive.
    /// </summary>
    /// <exception cref="CliException">The archive can't be read or has no executable.</exception>
    public static byte[] ExtractExecutable(byte[] archive, string runtimeIdentifier)
    {
        var executableName = GetExecutableName(runtimeIdentifier);
        try
        {
            var content = IsWindows(runtimeIdentifier)
                ? ExtractFromZip(archive, executableName)
                : ExtractFromTarGz(archive, executableName);
            return content
                ?? throw new CliException(
                    Globals.ExitCodes.UpdateFailed,
                    logMessage: true,
                    $"The archive {GetFileName(runtimeIdentifier)} has no {executableName}."
                );
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or EndOfStreamException)
        {
            throw new CliException(
                Globals.ExitCodes.UpdateFailed,
                logMessage: true,
                $"The archive {GetFileName(runtimeIdentifier)} can't be read: {ex.Message}",
                ex
            );
        }
    }

    private static byte[]? ExtractFromZip(byte[] archive, string executableName)
    {
        using var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read);
        var entry = zip.Entries.FirstOrDefault(e => e.FullName.TrimStart('.', '/') == executableName);
        if (entry == null)
        {
            return null;
        }

        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static byte[]? ExtractFromTarGz(byte[] archive, string executableName)
    {
        using var gzip = new GZipStream(new MemoryStream(archive), CompressionMode.Decompress);
        using var tar = new TarReader(gzip);
        while (tar.GetNextEntry() is { } entry)
        {
            if (
                entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile
                && entry.Name.TrimStart('.', '/') == executableName
                && entry.DataStream != null
            )
            {
                using var buffer = new MemoryStream();
                entry.DataStream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }

        return null;
    }

    private static bool IsWindows(string runtimeIdentifier) =>
        runtimeIdentifier.StartsWith("win-", StringComparison.Ordinal);
}
