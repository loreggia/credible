namespace Credible.Shared.Models.Search;

/// <summary>
/// An operator of a search query, e.g. <c>is:expired</c> or <c>-in:Apps/Web</c>.
/// </summary>
/// <param name="Key">The operator's name in lower case, e.g. <c>is</c>.</param>
/// <param name="Value">The operator's value, e.g. <c>expired</c>; the names of <c>type:</c> and <c>is:</c> in lower
/// case.</param>
/// <param name="IsNegated">Whether the operator had a leading <c>-</c>, so only items that don't match it are
/// found.</param>
public sealed record SearchFilter(string Key, string Value, bool IsNegated = false);
