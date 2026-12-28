using System.Globalization;
using System.Resources;
using Credible.Server.UI.Resources;
using Credible.Server.UI.Utilities;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Credible.Server.UI.Tests.Utilities;

public class FluentLocalizerTest
{
    /// <summary>
    /// A new text of the library, e.g. after an update, needs an entry in <c>FluentTexts.resx</c>, and one that the
    /// library no longer has can be removed.
    /// </summary>
    [Test]
    public async Task HasTheTextsOfTheLibrary()
    {
        var library = Keys(
            new ResourceManager(
                "Microsoft.FluentUI.AspNetCore.Components.Localization.LanguageResource",
                typeof(IFluentLocalizer).Assembly
            )
        );

        // a sample of the library's own tests
        await Assert.That(Keys(FluentTexts.ResourceManager)).IsEquivalentTo(library.Except(["Fake_Hello"]));
    }

    [Test]
    [Arguments("en", "Page 2 of 5")]
    [Arguments("de", "Seite 2 von 5")]
    public async Task Translates(string language, string expected)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);

        await Assert.That(new FluentLocalizer()["Paginator_Status", 2, 5]).IsEqualTo(expected);
    }

    [Test]
    public async Task UnknownText_IsTheLibrarys()
    {
        await Assert.That(new FluentLocalizer()["Fake_Hello", "Jane"]).IsEqualTo("Hello Jane");
    }

    private static List<string> Keys(ResourceManager resources)
    {
        var set = resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!;
        return set.Cast<System.Collections.DictionaryEntry>().Select(e => (string)e.Key).ToList();
    }
}
