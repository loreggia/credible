using System.Text.RegularExpressions;

namespace Credible.Server.UI.Components;

public partial class TextWithLinks
{
    /// <summary>
    /// The links that replace the placeholders.
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<TextLink> Links { get; set; } = [];

    /// <summary>
    /// The text from a resource file, with a placeholder for each link (<c>{0}</c>, <c>{1}</c>, ...); it can have
    /// markup, e.g. for code.
    /// </summary>
    [Parameter, EditorRequired]
    public string Text { get; set; } = null!;

    [GeneratedRegex(@"\{(\d+)\}")]
    private static partial Regex PlaceholderRegex();
}

/// <summary>
/// A link of a <see cref="TextWithLinks"/>.
/// </summary>
/// <param name="Href">Its address.</param>
/// <param name="Text">Its text.</param>
/// <param name="IsExternal">Whether it opens in a new tab.</param>
public sealed record TextLink(string Href, string Text, bool IsExternal = false);
