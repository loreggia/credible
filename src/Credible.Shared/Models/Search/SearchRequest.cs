namespace Credible.Shared.Models.Search;

/// <summary>
/// Searches the folders, secrets and transforms the caller may read, and the users, user groups, clients and roles of
/// the areas they may read. Secrets are found by name and path, never by value.
/// </summary>
/// <param name="Q">The query: words that the name or path has to contain, and operators such as <c>is:expired</c>
/// (see <see cref="SearchQueryParser"/>).</param>
public sealed record SearchRequest(string? Q)
{
    public const int DefaultTake = 5;
    public const int MaxTake = 100;

    /// <summary>
    /// The most results per type, at most <see cref="MaxTake"/>; <see cref="DefaultTake"/> if not set.
    /// </summary>
    public int? Take { get; init; }

    /// <summary>
    /// Only these types of results; all of them if not set. A <c>type:</c> operator in the query narrows them down
    /// further.
    /// </summary>
    public IReadOnlyList<SearchResultType>? Types { get; init; }
}
