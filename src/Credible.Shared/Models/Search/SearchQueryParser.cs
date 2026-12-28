using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Credible.Shared.Resources;

namespace Credible.Shared.Models.Search;

/// <summary>
/// Parses search queries like <c>db is:expiring env:production -in:Archive</c>. A query has words, which the name or
/// path of a result has to contain, and operators (<c>key:value</c>), which filter the results:
/// <list type="bullet">
/// <item><c>type:</c> folder, secret (value or file), value, file, transform, user, group, client or role; several
/// match any of them.</item>
/// <item><c>in:</c> a folder path: items in that folder and its subfolders.</item>
/// <item><c>env:</c> an environment: secrets with an override in it. The status operators then look at those
/// overrides.</item>
/// <item><c>is:</c> active, expiring (expires within the warning window or has expired), expired or revoked.</item>
/// <item><c>expires:</c> and <c>updated:</c> a comparison, e.g. <c>&lt;14d</c> or <c>&gt;2027-01-01</c> (see
/// <see cref="SearchComparison"/>).</item>
/// <item><c>by:</c> a user or client who created or changed it.</item>
/// </list>
/// A leading <c>-</c> negates an operator, and values with spaces are quoted (<c>in:"Shared configs"</c>). Quoted
/// words are phrases. An unknown operator or an invalid value is an error.
/// </summary>
public static class SearchQueryParser
{
    /// <summary>
    /// The names of the operators.
    /// </summary>
    public static class Keys
    {
        public const string By = "by";
        public const string Env = "env";
        public const string Expires = "expires";
        public const string In = "in";
        public const string Is = "is";
        public const string Type = "type";
        public const string Updated = "updated";
    }

    /// <summary>
    /// The values of <c>is:</c>.
    /// </summary>
    public static class Statuses
    {
        public const string Active = "active";
        public const string Expired = "expired";
        public const string Expiring = "expiring";
        public const string Revoked = "revoked";
    }

    /// <summary>
    /// The values of <c>type:</c>.
    /// </summary>
    public static class Types
    {
        public const string Client = "client";
        public const string File = "file";
        public const string Folder = "folder";
        public const string Group = "group";
        public const string Role = "role";
        public const string Secret = "secret";
        public const string Transform = "transform";
        public const string User = "user";
        public const string Value = "value";
    }

    /// <summary>
    /// The operators and the values to suggest for them, e.g. while typing.
    /// </summary>
    public static IReadOnlyList<SearchOperator> Operators =>
        [
            new(
                Keys.Type,
                SearchQueryTexts.OperatorType,
                [
                    Types.Folder,
                    Types.Secret,
                    Types.Value,
                    Types.File,
                    Types.Transform,
                    Types.User,
                    Types.Group,
                    Types.Client,
                    Types.Role,
                ]
            ),
            new(Keys.In, SearchQueryTexts.OperatorIn, []),
            new(Keys.Env, SearchQueryTexts.OperatorEnv, []),
            new(
                Keys.Is,
                SearchQueryTexts.OperatorIs,
                [Statuses.Active, Statuses.Expiring, Statuses.Expired, Statuses.Revoked]
            ),
            new(Keys.Expires, SearchQueryTexts.OperatorExpires, ["<7d", "<14d", "<30d", ">30d"]),
            new(Keys.Updated, SearchQueryTexts.OperatorUpdated, ["<1d", "<7d", "<30d", ">90d"]),
            new(Keys.By, SearchQueryTexts.OperatorBy, []),
        ];

    /// <summary>
    /// Parses a query.
    /// </summary>
    /// <param name="text">The query; null or blank is the empty query.</param>
    /// <exception cref="FormatException">The query has an unknown operator, an invalid value or an unclosed
    /// quote.</exception>
    public static SearchQuery Parse(string? text) =>
        TryParse(text, out var query, out var error) ? query : throw new FormatException(error);

    /// <summary>
    /// Parses a query.
    /// </summary>
    /// <param name="text">The query; null or blank is the empty query.</param>
    /// <param name="query">The parsed query, or the empty query if it's invalid.</param>
    /// <param name="error">Why the query is invalid, e.g. <c>Unknown operator 'color:'.</c></param>
    /// <returns>Whether the query is valid.</returns>
    public static bool TryParse(string? text, out SearchQuery query, [NotNullWhen(false)] out string? error)
    {
        query = SearchQuery.Empty;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var terms = new List<string>();
        var filters = new List<SearchFilter>();
        var i = 0;
        while (i < text.Length)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                i++;
                continue;
            }

            var negated = text[i] == '-' && i + 1 < text.Length && !char.IsWhiteSpace(text[i + 1]);
            if (negated)
            {
                i++;
            }

            // the token up to the next space outside quotes, and where its first colon outside quotes is
            var token = new StringBuilder();
            int? colon = null;
            var quoted = false;
            while (i < text.Length && !char.IsWhiteSpace(text[i]))
            {
                if (text[i] == '"')
                {
                    var end = text.IndexOf('"', i + 1);
                    if (end < 0)
                    {
                        error = SearchQueryTexts.QuoteNotClosed;
                        return false;
                    }

                    token.Append(text, i + 1, end - i - 1);
                    quoted = true;
                    i = end + 1;
                    continue;
                }

                if (text[i] == ':' && colon == null && !quoted)
                {
                    colon = token.Length;
                }

                token.Append(text[i]);
                i++;
            }

            var value = token.ToString();
            if (colon is { } c && c > 0 && value[..c].All(char.IsAsciiLetter))
            {
                var filter = ParseFilter(value[..c].ToLowerInvariant(), value[(c + 1)..], negated, out error);
                if (filter == null)
                {
                    error ??= SearchQueryTexts.InvalidOperator;
                    return false;
                }

                filters.Add(filter);
            }
            else if (value.Length > 0)
            {
                // a dash before a word isn't a negation, words can't be excluded
                terms.Add(negated && !quoted ? "-" + value : value);
            }
        }

        query = new SearchQuery(terms, filters);
        return true;
    }

    private static SearchFilter? ParseFilter(string key, string value, bool negated, out string? error)
    {
        error = null;
        var op = Operators.FirstOrDefault(o => o.Key == key);
        if (op == null)
        {
            error = Format(
                SearchQueryTexts.UnknownOperator,
                key,
                string.Join(", ", Operators.Select(o => o.Key + ":"))
            );
            return null;
        }

        value = value.Trim();
        if (value.Length == 0)
        {
            error = Format(SearchQueryTexts.ValueMissing, key);
            return null;
        }

        switch (key)
        {
            case Keys.Type or Keys.Is:
                value = value.ToLowerInvariant();
                if (!op.Values.Contains(value))
                {
                    error = Format(SearchQueryTexts.UnknownValue, value, key, string.Join(", ", op.Values));
                    return null;
                }

                break;

            case Keys.Expires
            or Keys.Updated:
                if (!SearchComparison.TryParse(value, out _))
                {
                    error = Format(SearchQueryTexts.InvalidValue, value, key, SearchComparison.Format);
                    return null;
                }

                break;

            case Keys.In:
                value = value.Trim('/');
                if (value.Length == 0)
                {
                    error = Format(SearchQueryTexts.FolderPathMissing, key);
                    return null;
                }

                break;
        }

        return new SearchFilter(key, value, negated);
    }

    private static string Format(string text, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, text, arguments);
}

/// <summary>
/// An operator of the search queries.
/// </summary>
/// <param name="Key">Its name, e.g. <c>is</c>.</param>
/// <param name="Description">What it filters by.</param>
/// <param name="Values">The values to suggest; empty if they're free text, e.g. a folder path.</param>
public sealed record SearchOperator(string Key, string Description, IReadOnlyList<string> Values);
