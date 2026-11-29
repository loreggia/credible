namespace Credible.Server.UI.Pages.Search.Models;

/// <summary>
/// An entry of a search page's filter control.
/// </summary>
/// <param name="Value">The operator's value; empty for none.</param>
/// <param name="Text">What's shown.</param>
public sealed record SearchFilterOption(string Value, string Text);
