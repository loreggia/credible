using Credible.Shared.Models.Search;

namespace Credible.Server.UI.Pages.Search.Models;

/// <summary>
/// An operator or value to complete the word being typed in a search query with.
/// </summary>
/// <param name="Label">What's shown, e.g. <c>is:expired</c>.</param>
/// <param name="Description">What the operator filters by.</param>
/// <param name="Text">The query with the word completed.</param>
public sealed record SearchSuggestion(string Label, string Description, string Text);

public static class SearchSuggestions
{
    /// <summary>
    /// The suggestions for the last word of a query: the operators that start with it (<c>i</c> → <c>in:</c>,
    /// <c>is:</c>), or the values of its operator (<c>is:</c> → <c>is:expired</c>, …). None while the query ends
    /// with a space or inside a quote.
    /// </summary>
    /// <param name="text">The query as typed.</param>
    /// <param name="environments">The environments' names, the values of <c>env:</c>.</param>
    public static IReadOnlyList<SearchSuggestion> For(string? text, IReadOnlyList<string>? environments = null)
    {
        if (string.IsNullOrEmpty(text) || char.IsWhiteSpace(text[^1]) || text.Count(c => c == '"') % 2 == 1)
        {
            return [];
        }

        var start = text.LastIndexOfAny([' ', '\t']) + 1;
        var prefix = text[..start];
        var word = text[start..];
        var negation = word.StartsWith('-') ? "-" : "";
        var body = word[negation.Length..];

        var colon = body.IndexOf(':');
        if (colon < 0)
        {
            if (body.Length == 0 || !body.All(char.IsAsciiLetter))
            {
                return [];
            }

            return SearchQueryParser
                .Operators.Where(o => o.Key.StartsWith(body, StringComparison.OrdinalIgnoreCase))
                .Select(o => new SearchSuggestion($"{negation}{o.Key}:", o.Description, $"{prefix}{negation}{o.Key}:"))
                .ToList();
        }

        var key = body[..colon].ToLowerInvariant();
        var partial = body[(colon + 1)..];
        var op = SearchQueryParser.Operators.FirstOrDefault(o => o.Key == key);
        if (op == null)
        {
            return [];
        }

        var values = key == SearchQueryParser.Keys.Env ? environments ?? [] : op.Values;
        return values
            .Where(v =>
                v.StartsWith(partial, StringComparison.OrdinalIgnoreCase)
                && !v.Equals(partial, StringComparison.OrdinalIgnoreCase)
            )
            .Select(v => new SearchSuggestion(
                $"{negation}{key}:{v}",
                op.Description,
                $"{prefix}{negation}{key}:{(v.Contains(' ') ? $"\"{v}\"" : v)} "
            ))
            .ToList();
    }
}
