using System.Text;

namespace Credible.Shared.Models.Search;

/// <summary>
/// A parsed search query (see <see cref="SearchQueryParser"/>): the words to look for and the operators. Writing it
/// back with <see cref="ToString"/> gives a query that parses to the same one.
/// </summary>
public sealed record SearchQuery
{
    public static readonly SearchQuery Empty = new([], []);

    public SearchQuery(IReadOnlyList<string> terms, IReadOnlyList<SearchFilter> filters)
    {
        Terms = terms;
        Filters = filters;
    }

    /// <summary>
    /// The operators, in the order of the query.
    /// </summary>
    public IReadOnlyList<SearchFilter> Filters { get; }

    /// <summary>
    /// Whether the query has neither words nor operators.
    /// </summary>
    public bool IsEmpty => Terms.Count == 0 && Filters.Count == 0;

    /// <summary>
    /// The words (or quoted phrases) that the name or path of a result has to contain, ignoring case.
    /// </summary>
    public IReadOnlyList<string> Terms { get; }

    /// <summary>
    /// The operators with this key that aren't negated.
    /// </summary>
    /// <param name="key">The operator's name, e.g. <c>is</c>.</param>
    public IEnumerable<SearchFilter> Get(string key) =>
        Filters.Where(f => !f.IsNegated && string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The value of the first operator with this key that isn't negated, or null.
    /// </summary>
    /// <param name="key">The operator's name, e.g. <c>is</c>.</param>
    public string? GetValue(string key) => Get(key).FirstOrDefault()?.Value;

    public override string ToString()
    {
        var parts = Terms
            .Select(Quote)
            .Concat(Filters.Select(f => $"{(f.IsNegated ? "-" : "")}{f.Key}:{Quote(f.Value)}"));
        return string.Join(' ', parts);
    }

    /// <summary>
    /// The query with the operators of this key replaced by one with the value, or removed if the value is null or
    /// empty. Negated operators of the key are kept.
    /// </summary>
    /// <param name="key">The operator's name, e.g. <c>is</c>.</param>
    /// <param name="value">The new value.</param>
    public SearchQuery With(string key, string? value)
    {
        var filters = Filters
            .Where(f => f.IsNegated || !string.Equals(f.Key, key, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (!string.IsNullOrWhiteSpace(value))
        {
            filters.Add(new SearchFilter(key.ToLowerInvariant(), value.Trim()));
        }

        return new SearchQuery(Terms, filters);
    }

    /// <summary>
    /// The query with other words, e.g. from a search box next to the operators' controls.
    /// </summary>
    /// <param name="terms">The words.</param>
    public SearchQuery WithTerms(IEnumerable<string> terms) => new(terms.ToList(), Filters);

    private static string Quote(string value)
    {
        // a word that would be read as an operator or a negation is quoted too, so it stays a word
        var needsQuotes =
            value.Length == 0 || value.Any(char.IsWhiteSpace) || value.Contains(':') || value.StartsWith('-');
        if (!needsQuotes)
        {
            return value;
        }

        // quotes can't be escaped; the parser never returns a value with one
        return new StringBuilder().Append('"').Append(value.Replace("\"", "")).Append('"').ToString();
    }
}
