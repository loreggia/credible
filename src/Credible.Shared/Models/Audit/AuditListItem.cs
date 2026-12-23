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
/// <param name="Key">
/// The key of the changed row, e.g. <c>12</c>. <c>null</c> if it has several columns, which are fields then, or isn't
/// known: a created row has a temporary one in the audit log, so its key is only known while the row exists.
/// </param>
/// <param name="Fields">
/// The row's values, or for an update the changed ones, with the rows they refer to by name; without what says nothing
/// to a reader, e.g. concurrency tokens, and the creator and modifier (the entry has them).
/// </param>
/// <param name="UserName">
/// The email of the user or the name of the client that made the change, <c>System</c> for the server itself, or
/// <c>null</c> if it no longer exists.
/// </param>
/// <param name="Entity">The name of the changed entity (see <see cref="AuditEntities"/>).</param>
/// <param name="Name">
/// The name of the changed row, e.g. a secret's path, with its environment, or a client's name; <c>null</c> if it isn't
/// known.
/// </param>
public record AuditListItem(
    DateTimeOffset Date,
    string Type,
    string UserId,
    string? Table,
    string? Key,
    IReadOnlyList<AuditField> Fields,
    string? UserName = null,
    string? Entity = null,
    string? Name = null
);
