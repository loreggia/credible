namespace Credible.Shared;

/// <summary>
/// The languages of the texts, as language tags without a region.
/// </summary>
public static class Languages
{
    /// <summary>
    /// The language used when none is chosen or a text isn't translated.
    /// </summary>
    public const string Default = "en";

    /// <summary>
    /// All languages the texts are available in. The UI's <c>Culture.ts</c> has the same list.
    /// </summary>
    public static IReadOnlyList<Language> All { get; } =
    [new(Default, "English", "en-US"), new("de", "Deutsch", "de-DE")];

    /// <summary>
    /// The tags of <see cref="All"/>.
    /// </summary>
    public static IReadOnlyList<string> Supported { get; } = [.. All.Select(l => l.Tag)];

    /// <summary>
    /// Whether the language can be shown to users yet, while the texts are being translated: until then the languages
    /// aren't offered, and the browser's language is ignored. The UI's <c>Culture.ts</c> has the same switch.
    /// </summary>
    public static bool IsSelectionEnabled { get; } = false;
}

/// <summary>
/// A language of the texts.
/// </summary>
/// <param name="Tag">The language tag, without a region.</param>
/// <param name="Name">
/// The language's own name. It's written out, as Blazor loads only the current culture's data and so doesn't know the
/// names of all others.
/// </param>
/// <param name="DefaultCulture">The culture used when the browser doesn't prefer a region.</param>
public sealed record Language(string Tag, string Name, string DefaultCulture);
