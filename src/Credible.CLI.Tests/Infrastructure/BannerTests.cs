using System.Text.RegularExpressions;
using Credible.CLI.Infrastructure;
using Spectre.Console;

namespace Credible.CLI.Tests.Infrastructure;

public partial class BannerTests
{
    [Test]
    public async Task Write_WithUnicode_DrawsTheMark()
    {
        var (console, output) = CreateConsole(unicode: true);

        Banner.Write(console);

        var text = PlainText(output);
        await Assert.That(text).Contains("│ ■   credible cli  v");
        await Assert.That(text).Contains("╭───");
    }

    [Test]
    public async Task Write_WithoutUnicode_UsesTheAsciiFallback()
    {
        var (console, output) = CreateConsole(unicode: false);

        Banner.Write(console);

        var text = PlainText(output);
        await Assert.That(text).StartsWith("(# credible cli v");
        await Assert.That(text).DoesNotContain("■");
    }

    // the console may still write styles (e.g. bold) as escape codes
    private static string PlainText(StringWriter output) => AnsiEscapeCode().Replace(output.ToString(), "");

    [GeneratedRegex(@"\e\[[0-9;]*m")]
    private static partial Regex AnsiEscapeCode();

    private static (IAnsiConsole Console, StringWriter Output) CreateConsole(bool unicode)
    {
        var output = new StringWriter();
        var console = AnsiConsole.Create(
            new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.No,
                ColorSystem = ColorSystemSupport.NoColors,
                Out = new AnsiConsoleOutput(output),
            }
        );
        console.Profile.Capabilities.Unicode = unicode;

        return (console, output);
    }
}
