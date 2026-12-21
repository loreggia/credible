namespace Credible.Server.UI.Pages.Audit.Models;

/// <summary>
/// An option of one of the audit log's filters.
/// </summary>
/// <param name="Value">The value sent to the server, or empty for any.</param>
/// <param name="Text">The text shown.</param>
public sealed record AuditFilterOption(string Value, string Text);
