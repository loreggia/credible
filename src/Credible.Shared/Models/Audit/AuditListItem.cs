namespace Credible.Shared.Models.Audit;

/// <summary>
/// An entry of the audit log.
/// </summary>
/// <param name="Date">When the change was made.</param>
/// <param name="Type">The kind of change.</param>
/// <param name="UserId">
/// The ID of the user or client that made the change, or <see cref="AuditEntities.SystemUserId"/> for the server itself.
/// </param>
/// <param name="Table">The changed table.</param>
/// <param name="PrimaryKey">The key of the changed row, as JSON.</param>
/// <param name="AffectedColumns">The changed columns, as JSON.</param>
/// <param name="OldValues">The values before the change, as JSON.</param>
/// <param name="NewValues">The values after the change, as JSON.</param>
/// <param name="UserName">
/// The email of the user or the name of the client that made the change, <c>System</c> for the server itself, or
/// <c>null</c> if it no longer exists.
/// </param>
/// <param name="Entity">The name of the changed entity (see <see cref="AuditEntities"/>).</param>
public record AuditListItem(
    DateTimeOffset Date,
    string Type,
    string UserId,
    string? Table,
    string? PrimaryKey,
    string? AffectedColumns,
    string? OldValues,
    string? NewValues,
    string? UserName = null,
    string? Entity = null
);
