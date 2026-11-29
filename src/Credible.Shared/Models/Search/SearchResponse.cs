namespace Credible.Shared.Models.Search;

/// <summary>
/// The results of a search, grouped by type, in the order of <see cref="SearchResultType"/>. Only types with results
/// are listed.
/// </summary>
/// <param name="Groups">The groups.</param>
public sealed record SearchResponse(IReadOnlyList<SearchResultGroup> Groups);

/// <summary>
/// The results of one type, best matches first: names that start with a word of the query, then names that contain
/// one, then the items whose path matched.
/// </summary>
/// <param name="Type">The type of the results.</param>
/// <param name="TotalCount">How many results of the type were found, also those that weren't returned.</param>
/// <param name="Items">The results, at most the request's <see cref="SearchRequest.Take"/>.</param>
public sealed record SearchResultGroup(SearchResultType Type, int TotalCount, IReadOnlyList<SearchResult> Items);
