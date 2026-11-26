using System.Text;
using Credible.CLI.Commands;

namespace Credible.CLI.Tests.Commands;

public class TextFileFormatTests
{
    public static IEnumerable<Func<Encoding>> Encodings() =>
        [
            () => new UTF8Encoding(true),
            () => new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
            () => new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
            () => new UTF32Encoding(bigEndian: false, byteOrderMark: true),
            () => new UTF32Encoding(bigEndian: true, byteOrderMark: true),
        ];

    [Test]
    public async Task WithoutBom_IsUtf8WithoutBom()
    {
        var (text, format) = TextFileFormat.Read(Encoding.UTF8.GetBytes("ä=1"));

        await Assert.That(text).IsEqualTo("ä=1");
        var written = format.Write("ä=2");
        await Assert.That(Convert.ToHexString(written)).IsEqualTo(Convert.ToHexString(Encoding.UTF8.GetBytes("ä=2")));
    }

    [Test]
    [MethodDataSource(nameof(Encodings))]
    public async Task WithBom_EncodingAndBomAreKept(Encoding encoding)
    {
        var input = encoding.GetPreamble().Concat(encoding.GetBytes("ä=1")).ToArray();

        var (text, format) = TextFileFormat.Read(input);

        await Assert.That(text).IsEqualTo("ä=1");
        var expected = encoding.GetPreamble().Concat(encoding.GetBytes("ä=2")).ToArray();
        await Assert.That(Convert.ToHexString(format.Write("ä=2"))).IsEqualTo(Convert.ToHexString(expected));
    }

    [Test]
    [Arguments("a\r\nb\r\n", "x\ny\n", "x\r\ny\r\n")]
    [Arguments("a\nb\n", "x\r\ny\r\n", "x\ny\n")]
    [Arguments("a\r\nb\r\nc\nd", "x\ny", "x\r\ny")] // mixed: the more common one
    public async Task LineEndings_AreKept(string input, string output, string expected)
    {
        var (_, format) = TextFileFormat.Read(Encoding.UTF8.GetBytes(input));

        await Assert.That(Encoding.UTF8.GetString(format.Write(output))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("a\nb\n", "x\ny", "x\ny\n")]
    [Arguments("a\nb", "x\ny\n", "x\ny")]
    [Arguments("a\r\nb", "x\r\ny\r\n", "x\r\ny")]
    [Arguments("a\r\nb\r\n", "x\r\ny", "x\r\ny\r\n")]
    public async Task TrailingNewLine_IsKept(string input, string output, string expected)
    {
        var (_, format) = TextFileFormat.Read(Encoding.UTF8.GetBytes(input));

        await Assert.That(Encoding.UTF8.GetString(format.Write(output))).IsEqualTo(expected);
    }

    [Test]
    public async Task SingleLineInput_LeavesOutputLineEndings()
    {
        var (_, format) = TextFileFormat.Read(Encoding.UTF8.GetBytes("{}"));

        await Assert
            .That(Encoding.UTF8.GetString(format.Write("{\r\n  \"a\": 1\r\n}")))
            .IsEqualTo("{\r\n  \"a\": 1\r\n}");
    }

    [Test]
    public async Task EmptyOutput_StaysEmpty()
    {
        var (_, format) = TextFileFormat.Read(Encoding.UTF8.GetBytes("a\n"));

        await Assert.That(format.Write("")).IsEmpty();
    }
}
