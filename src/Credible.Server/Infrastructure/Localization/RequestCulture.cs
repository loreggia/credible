using System.Globalization;
using Credible.Shared;
using Microsoft.Net.Http.Headers;

namespace Credible.Server.Infrastructure.Localization;

/// <summary>
/// Picks the culture of a request: the language that was chosen, else the browser's, in the region the browser prefers
/// for it. The UI's <c>Culture.ts</c> does the same in the browser.
/// </summary>
public static class RequestCulture
{
    /// <summary>
    /// Every culture of the supported languages, e.g. <c>de</c>, <c>de-DE</c> and <c>de-CH</c>.
    /// </summary>
    public static IReadOnlyList<CultureInfo> SupportedCultures { get; } =
        CultureInfo
            .GetCultures(CultureTypes.AllCultures)
            .Where(c => Languages.Supported.Contains(c.TwoLetterISOLanguageName) && c.Name.Length > 0)
            .ToList();

    /// <summary>
    /// The culture of requests that don't ask for a language, e.g. the CLI's.
    /// </summary>
    public static CultureInfo Default { get; } = GetDefaultCulture(Languages.Default);

    /// <summary>
    /// Picks the culture.
    /// </summary>
    /// <param name="chosenLanguage">The language the user chose, or null for the browser's.</param>
    /// <param name="acceptLanguage">The request's <c>Accept-Language</c> header.</param>
    /// <param name="followBrowser">Whether the browser's language is used if none was chosen.</param>
    public static CultureInfo Pick(string? chosenLanguage, IList<string?> acceptLanguage, bool followBrowser)
    {
        var preferred = GetPreferredCultures(acceptLanguage);

        var language = Languages.Supported.Contains(chosenLanguage) ? chosenLanguage : null;
        if (language == null && followBrowser)
        {
            language = preferred.FirstOrDefault()?.TwoLetterISOLanguageName;
        }

        if (language == null)
        {
            return Default;
        }

        return preferred.FirstOrDefault(c => !c.IsNeutralCulture && c.TwoLetterISOLanguageName == language)
            ?? GetDefaultCulture(language);
    }

    private static CultureInfo GetDefaultCulture(string language) =>
        CultureInfo.GetCultureInfo(Languages.All.Single(l => l.Tag == language).DefaultCulture);

    /// <summary>
    /// The supported cultures in the header, the most preferred first.
    /// </summary>
    private static List<CultureInfo> GetPreferredCultures(IList<string?> acceptLanguage)
    {
        if (!StringWithQualityHeaderValue.TryParseList(acceptLanguage.OfType<string>().ToList(), out var values))
        {
            return [];
        }

        // a stable sort, so that languages of the same quality keep their order
        return values
            .Where(v => v.Quality != 0)
            .OrderByDescending(v => v.Quality ?? 1)
            .Select(v =>
                SupportedCultures.FirstOrDefault(c => v.Value.Equals(c.Name, StringComparison.OrdinalIgnoreCase))
            )
            .OfType<CultureInfo>()
            .ToList();
    }
}
