using Credible.Shared.Models.Secrets;

namespace Credible.Shared.Models.Search;

/// <summary>
/// A search result.
/// </summary>
/// <param name="Type">What it is.</param>
/// <param name="Id">The uid, or the client id of a client.</param>
/// <param name="Name">The name, or a user's e-mail address.</param>
/// <param name="Path">The path of a folder, secret or transform, e.g. <c>Apps/Web/Db</c>; null for the
/// others.</param>
/// <param name="Route">Where the admin UI shows it, e.g. <c>/secrets?folder=…&amp;item=…</c>.</param>
public sealed record SearchResult(SearchResultType Type, string Id, string Name, string? Path, string Route)
{
    /// <summary>
    /// The earliest expiry of a secret's values that aren't revoked (of the query's environment, if it has an
    /// <c>env:</c> operator), or null.
    /// </summary>
    public SecretExpiry? Expiry { get; init; }

    /// <summary>
    /// Whether one of a secret's values (of the query's environment, if it has an <c>env:</c> operator) is revoked.
    /// </summary>
    public bool IsRevoked { get; init; }

    /// <summary>
    /// Whether a secret holds a text value or a file; null for the other types.
    /// </summary>
    public SecretKind? Kind { get; init; }
}
