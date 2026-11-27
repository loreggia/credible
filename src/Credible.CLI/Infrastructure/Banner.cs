using System.Reflection;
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
        var version = Markup.Escape(GetVersion());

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

    private static string GetVersion()
    {
        var assembly = typeof(Banner).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrEmpty(version))
        {
            return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        }

        // without the commit hash that the SDK appends (1.2.3+abc123)
        var metadataIndex = version.IndexOf('+');
        return metadataIndex < 0 ? version : version[..metadataIndex];
    }
}
