using System.Globalization;

namespace Credible.Server.UI.Utilities;

public static class FileSizes
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB"];

    /// <summary>
    /// Formats a size in bytes for people, e.g. <c>4.2 KB</c> (1 KB = 1024 bytes).
    /// </summary>
    /// <param name="bytes">The size in bytes.</param>
    public static string Format(long bytes)
    {
        double size = bytes;
        var unit = 0;
        while (size >= 1024 && unit < Units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes} B" : string.Create(CultureInfo.InvariantCulture, $"{size:0.#} {Units[unit]}");
    }
}
