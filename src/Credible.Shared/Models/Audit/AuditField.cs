namespace Credible.Shared.Models.Audit;

/// <summary>
/// A value of the row an audit entry changed, as the audit log shows it.
/// </summary>
/// <param name="Label">The value's name, e.g. <c>Expires at</c>.</param>
/// <param name="Value">
/// The value after an update, or the row's value when it was created, read or deleted; <c>null</c> if it has none.
/// </param>
/// <param name="OldValue">The value before an update.</param>
/// <param name="Changed">Whether the entry changed the value, so it has an old one.</param>
/// <param name="Format">How the values are shown.</param>
public record AuditField(
    string Label,
    string? Value,
    string? OldValue = null,
    bool Changed = false,
    AuditFieldFormat Format = AuditFieldFormat.Text
);

/// <summary>
/// How the values of an <see cref="AuditField"/> are shown.
/// </summary>
public enum AuditFieldFormat
{
    /// <summary>
    /// As they are.
    /// </summary>
    Text,

    /// <summary>
    /// A date and time (ISO 8601), shown in the browser's time zone.
    /// </summary>
    Date,

    /// <summary>
    /// A value the audit log leaves out, e.g. a password: only whether it has one is shown.
    /// </summary>
    Hidden,
}
