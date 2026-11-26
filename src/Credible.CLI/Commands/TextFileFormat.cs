using System.Text;

namespace Credible.CLI.Commands;

/// <summary>
/// The encoding, line endings and trailing newline of a text file, so that a transformed file can be written the way
/// the input was.
/// </summary>
/// <param name="Encoding">
/// The encoding, with a byte order mark (<see cref="Encoding.GetPreamble"/>) only if the file had one.
/// </param>
/// <param name="NewLine">The line ending, <c>\r\n</c> or <c>\n</c>, or <c>null</c> if the file has no line breaks.</param>
/// <param name="EndsWithNewLine">Whether the file ends with a line break.</param>
public sealed record TextFileFormat(Encoding Encoding, string? NewLine, bool EndsWithNewLine)
{
    /// <summary>
    /// UTF-8 without a byte order mark, for files without one.
    /// </summary>
    public static readonly Encoding DefaultEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Decodes a file and detects its format. The encoding is taken from the byte order mark; a file without one is
    /// read as UTF-8.
    /// </summary>
    public static (string Text, TextFileFormat Format) Read(byte[] content)
    {
        var encoding = DetectEncoding(content);
        var preambleLength = encoding.GetPreamble().Length;
        var text = encoding.GetString(content, preambleLength, content.Length - preambleLength);

        return (text, new TextFileFormat(encoding, DetectNewLine(text), text.EndsWith('\n') || text.EndsWith('\r')));
    }

    /// <summary>
    /// Converts <paramref name="text"/> to this format's line endings and trailing newline and encodes it, including
    /// the byte order mark if the input had one.
    /// </summary>
    public byte[] Write(string text)
    {
        if (NewLine != null)
        {
            text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
            if (NewLine != "\n")
            {
                text = text.Replace("\n", NewLine, StringComparison.Ordinal);
            }
        }

        var newLine = NewLine ?? "\n";
        var hasTrailingNewLine = text.EndsWith('\n') || text.EndsWith('\r');
        if (EndsWithNewLine && !hasTrailingNewLine && text.Length > 0)
        {
            text += newLine;
        }
        else if (!EndsWithNewLine && hasTrailingNewLine)
        {
            text = text.EndsWith("\r\n", StringComparison.Ordinal) ? text[..^2] : text[..^1];
        }

        var preamble = Encoding.GetPreamble();
        var bytes = new byte[preamble.Length + Encoding.GetByteCount(text)];
        preamble.CopyTo(bytes, 0);
        Encoding.GetBytes(text, 0, text.Length, bytes, preamble.Length);
        return bytes;
    }

    private static Encoding DetectEncoding(byte[] content)
    {
        // UTF-32 LE before UTF-16 LE: its byte order mark starts with the same two bytes
        return content switch
        {
            [0xEF, 0xBB, 0xBF, ..] => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            [0xFF, 0xFE, 0x00, 0x00, ..] => new UTF32Encoding(bigEndian: false, byteOrderMark: true),
            [0x00, 0x00, 0xFE, 0xFF, ..] => new UTF32Encoding(bigEndian: true, byteOrderMark: true),
            [0xFF, 0xFE, ..] => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            [0xFE, 0xFF, ..] => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            _ => DefaultEncoding,
        };
    }

    /// <summary>
    /// The more common line ending of <paramref name="text"/>, CRLF if there are as many as LF.
    /// </summary>
    private static string? DetectNewLine(string text)
    {
        var crLf = 0;
        var lf = 0;

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                if (i > 0 && text[i - 1] == '\r')
                {
                    crLf++;
                }
                else
                {
                    lf++;
                }
            }
        }

        if (crLf == 0 && lf == 0)
        {
            return null;
        }

        return crLf >= lf ? "\r\n" : "\n";
    }
}
