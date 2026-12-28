using Credible.Server.Infrastructure.Localization;
using Credible.Shared;

namespace Credible.Server.Tests.Infrastructure.Localization;

/// <summary>
/// Checks how the culture of a request is picked. Esperanto (<c>eo</c>) stands for a language that isn't supported.
/// </summary>
public class RequestCultureTest
{
    [Test]
    // the browser's language, with its region or the default one
    [Arguments(null, "de-CH,de;q=0.9,en;q=0.8", "de-CH")]
    [Arguments(null, "de", "de-DE")]
    [Arguments(null, "en-GB", "en-GB")]
    [Arguments(null, "en;q=0.5,de-at", "de-AT")]
    // the region may be in a later entry
    [Arguments(null, "de,de-CH;q=0.9", "de-CH")]
    // a region that isn't known for the language
    [Arguments(null, "de-US", "de-DE")]
    [Arguments(null, "de-US,en;q=0.9", "de-DE")]
    // languages that aren't supported are skipped
    [Arguments(null, "eo-001,eo;q=0.9,de;q=0.5", "de-DE")]
    [Arguments(null, "eo", "en-US")]
    [Arguments(null, "de;q=0", "en-US")]
    [Arguments(null, null, "en-US")]
    [Arguments(null, "not a language!", "en-US")]
    // a chosen language replaces the browser's, but not its region
    [Arguments("de", "en-GB", "de-DE")]
    [Arguments("en", "de-CH,en-GB;q=0.5", "en-GB")]
    [Arguments("de", null, "de-DE")]
    [Arguments("eo", "de-CH", "de-CH")]
    public async Task Pick_UsesTheChosenLanguage_ElseTheBrowsers(
        string? chosen,
        string? acceptLanguage,
        string expected
    )
    {
        var culture = RequestCulture.Pick(chosen, [acceptLanguage]);

        await Assert.That(culture.Name).IsEqualTo(expected);
    }

    [Test]
    public async Task EveryLanguage_HasADefaultCulture()
    {
        foreach (var language in Languages.Supported)
        {
            var culture = RequestCulture.Pick(language, []);

            await Assert.That(culture.TwoLetterISOLanguageName).IsEqualTo(language);
            await Assert.That(culture.IsNeutralCulture).IsFalse();
        }
    }
}
