using System.Net;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// Shows texts that have markup inside a sentence, e.g. code or strong text: the markup is a part of the text in the resource
/// file, so that translations can place it as their grammar needs it.
/// </summary>
public static class TextMarkup
{
    /// <summary>
    /// Fills in the placeholders of a text with markup. The arguments are plain text, so they're HTML-encoded.
    /// </summary>
    /// <param name="text">The text from a resource file.</param>
    /// <param name="arguments">The values of its placeholders.</param>
    public static MarkupString Format(string text, params string?[] arguments) =>
        new(
            string.Format(
                CultureInfo.CurrentCulture,
                text,
                [.. arguments.Select(a => (object?)WebUtility.HtmlEncode(a))]
            )
        );
}
