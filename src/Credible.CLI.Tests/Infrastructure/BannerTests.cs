using Credible.CLI.Infrastructure;
using Spectre.Console;

namespace Credible.CLI.Tests.Infrastructure;

public class BannerTests
{
    [Test]
    public async Task Write_WithUnicode_DrawsTheMark()
    {
        var (console, output) = CreateConsole(unicode: true);

        Banner.Write(console);

        await Assert.That(output.ToString()).Contains("│ ■   credible cli  v");
        await Assert.That(output.ToString()).Contains("╭───");
    }

    [Test]
    public async Task Write_WithoutUnicode_UsesTheAsciiFallback()
    {
        var (console, output) = CreateConsole(unicode: false);

        Banner.Write(console);

        await Assert.That(output.ToString()).StartsWith("(# credible cli v");
        await Assert.That(output.ToString()).DoesNotContain("■");
    }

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
