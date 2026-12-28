namespace Credible.Server.UI.Utilities;

/// <summary>
/// Translates the texts of the Fluent UI components, e.g. a data grid's column menu: <c>FluentTexts.resx</c> has the
/// library's texts with its keys.
/// </summary>
public sealed class FluentLocalizer : IFluentLocalizer
{
    public string this[string key, params object[] arguments] =>
        FluentTexts.ResourceManager.GetString(key, CultureInfo.CurrentUICulture) is { } text
            ? string.Format(CultureInfo.CurrentCulture, text, arguments)
            : IFluentLocalizer.GetDefault(key, arguments);
}
