namespace Credible.Shared.Models.Audit;

/// <summary>
/// A user or client that has entries in the audit log.
/// </summary>
/// <param name="Id">The ID, as <see cref="AuditListItem.UserId"/> gives it.</param>
/// <param name="Name">
/// The email of the user, the name of the client, <c>System</c> for the server itself, or the ID if it no longer exists.
/// </param>
public record AuditUser(string Id, string Name);
