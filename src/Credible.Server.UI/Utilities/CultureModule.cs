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
    /// be changed here, as Blazor loads only the data for that culture. This runs before Blazor loads the translations,
    /// so it must not read a text: the resource manager would keep the English one.
    /// </summary>
    /// <param name="jsRuntime">The JS runtime.</param>
    public static async Task ApplyLanguageAsync(IJSRuntime jsRuntime)
    {
        SetLanguage(Languages.Default);
        try
        {
            await using var module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            SetLanguage(await module.InvokeAsync<string>("getLanguage"));
        }
        catch (JSException ex)
        {
            // the app works without it, in English
            Console.Error.WriteLine($"The language couldn't be read: {ex.Message}");
        }
    }

    /// <summary>
    /// Shows the error bar of <c>index.html</c> in the picked language.
    /// </summary>
    /// <param name="jsRuntime">The JS runtime.</param>
    public static async Task ApplyErrorTextsAsync(IJSRuntime jsRuntime)
    {
        try
        {
            await using var module = await jsRuntime.InvokeAsync<IJSObjectReference>("import", ModulePath);
            await module.InvokeVoidAsync("setErrorTexts", CommonTexts.UnhandledError, CommonTexts.Reload);
        }
        catch (JSException ex)
        {
            // it stays in English
            Console.Error.WriteLine($"The error texts couldn't be set: {ex.Message}");
        }
    }

    private static void SetLanguage(string language) =>
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(language);
}
