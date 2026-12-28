using System.Text.Json;
using Credible.Shared;

namespace Credible.Server.UI.Tests.Browser;

/// <summary>
/// Checks how <c>Culture.ts</c> picks the language and the culture, and that it remembers the chosen one. Esperanto
/// (<c>eo</c>) stands for a language that isn't supported.
/// </summary>
public class CultureTest
{
    private const string Page = """
        <!doctype html>
        <script type="module">
          const result = {};
          try {
            const { pick, getChosen, setErrorTexts, defaultCultures, defaultLanguage, followBrowser } = await import("/culture.js");
            Object.assign(result, { defaultCultures, defaultLanguage, followBrowser });
            const format = ({ language, culture }) => `${language} ${culture ?? "browser"}`;
            result.picked = [
              pick(null, ["de-CH", "de", "en"], true),
              pick(null, ["de"], true),
              pick(null, ["de", "de-CH"], true),
              pick(null, ["eo-001", "en-GB"], true),
              pick(null, ["eo"], true),
              pick("de", ["en-GB"], true),
              pick("en", ["de-CH", "en-GB"], true),
              // while the browser's language isn't followed
              pick(null, ["de-CH"], false),
              pick("de", ["de-CH"], false),
            ].map(format);

            const read = (value) => {
              document.cookie = `.AspNetCore.Culture=${value}; path=/`;
              return getChosen();
            };
            const readLanguage = (l) => read(encodeURIComponent(`c=${l}|uic=${l}`));
            result.chosen = [getChosen(), ...LANGUAGES.map(readLanguage)];
            result.invalid = [readLanguage("eo"), readLanguage("constructor"), read("x"), read("%")];

            document.body.innerHTML =
              '<div id="blazor-error-ui"><span class="message">Error</span> <a class="reload">Reload</a></div>';
            setErrorTexts("Fehler", "Neu laden");
            result.errorBar = document.getElementById("blazor-error-ui").textContent;
          } catch (error) {
            result.error = String(error);
          }
          await fetch("/result", { method: "POST", body: JSON.stringify(result) });
        </script>
        """;

    [Test]
    public async Task PicksTheLanguageAndTheCulture(CancellationToken cancellationToken)
    {
        var json = await HeadlessBrowser.RunAsync(
            Page.Replace("LANGUAGES", JsonSerializer.Serialize(Languages.Supported)),
            new Dictionary<string, string> { ["/culture.js"] = "js/Culture.js" },
            cancellationToken
        );
        var result = JsonSerializer.Deserialize<CultureResult>(json, JsonSerializerOptions.Web)!;

        await Assert.That(result.Error).IsNull();
        await Assert
            .That(result.DefaultCultures.Select(c => $"{c.Key} {c.Value}"))
            .IsEquivalentTo(Languages.All.Select(l => $"{l.Tag} {l.DefaultCulture}"))
            .Because("Culture.ts must have the same languages as Languages.All");
        await Assert
            .That(string.Join(", ", result.Picked))
            .IsEqualTo("de de-CH, de de-DE, de de-CH, en en-GB, en en-US, de de-DE, en en-GB, en browser, de de-CH");
        string?[] chosen = [null, .. Languages.Supported];
        await Assert.That(string.Join(", ", result.Chosen)).IsEqualTo(string.Join(", ", chosen));
        string?[] invalid = [null, null, null, null];
        await Assert.That(string.Join(", ", result.Invalid)).IsEqualTo(string.Join(", ", invalid));

        await Assert.That(result.DefaultLanguage).IsEqualTo(Languages.Default);
        await Assert
            .That(result.FollowBrowser)
            .IsEqualTo(Languages.IsSelectionEnabled)
            .Because("followBrowser and Languages.IsSelectionEnabled must be switched together");
        await Assert.That(result.ErrorBar).IsEqualTo("Fehler Neu laden");
    }

    /// <summary>
    /// What the page found out.
    /// </summary>
    /// <param name="DefaultCultures">The supported languages with their default cultures.</param>
    /// <param name="Picked">The picked languages and cultures.</param>
    /// <param name="Chosen">The languages read from the cookie: without one, and of each language.</param>
    /// <param name="Invalid">The languages read from invalid cookies.</param>
    /// <param name="DefaultLanguage">The language used when none is chosen or supported.</param>
    /// <param name="FollowBrowser">Whether the browser's language is followed.</param>
    /// <param name="ErrorBar">The error bar's text after it's set.</param>
    /// <param name="Error">What went wrong in the page.</param>
    private sealed record CultureResult(
        Dictionary<string, string> DefaultCultures,
        string[] Picked,
        string?[] Chosen,
        string?[] Invalid,
        string DefaultLanguage,
        bool FollowBrowser,
        string ErrorBar,
        string? Error
    );
}
