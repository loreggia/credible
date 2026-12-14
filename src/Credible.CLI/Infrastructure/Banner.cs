using Credible.CLI.Update;
using Spectre.Console;

namespace Credible.CLI.Infrastructure;

/// <summary>
/// The CLI banner of the Credible brand: the "C" around a square and the version, in the brand's cyan.
/// </summary>
public static class Banner
{
    // ANSI cyan (36), which terminal themes adjust for dark and light backgrounds
    private const string BrandStyle = "teal";

    public static void Write(IAnsiConsole console)
    {
        var version = Markup.Escape(CliVersion.Current.ToString());

        if (console.Profile.Capabilities.Unicode)
        {
            console.MarkupLine($"[{BrandStyle}]╭───[/]");
            console.MarkupLine($"[{BrandStyle}]│ ■[/]   [bold]credible cli[/]  [grey]v{version}[/]");
            console.MarkupLine($"[{BrandStyle}]╰───[/]");
        }
        else
        {
            console.MarkupLine($"[{BrandStyle}](#[/] [bold]credible cli[/] [grey]v{version}[/]");
        }

        console.WriteLine();
    }
}
