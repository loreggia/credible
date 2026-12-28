using System.Globalization;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// The script that picks the language and the culture before Blazor starts (<c>Culture.ts</c>).
/// </summary>
public static class CultureModule
{
    public const string ModulePath = "./js/Culture.js";

    /// <summary>
    /// Shows the texts in the picked language. The culture for dates and numbers is already set by Blazor; it must not
    /// be changed here, as Blazor loads only the data for that culture.
    /// </summary>
    /// <param name="jsRuntime">The JS runtime.</param>
    public static async Task ApplyLanguageAsync(IJSRuntime jsRuntime)
    {
        var language = Languages.Default;
        try
        {
            await using var module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            language = await module.InvokeAsync<string>("getLanguage");
        }
        catch (JSException ex)
        {
            // the app works without it, in English
            Console.Error.WriteLine($"The language couldn't be read: {ex.Message}");
        }

        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(language);
    }
}
