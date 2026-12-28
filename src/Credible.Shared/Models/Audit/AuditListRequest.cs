namespace Credible.Shared.Models.Audit;

/// <summary>
/// Lists the entries of the audit log, newest first. <see cref="ListRequest{T}.Filter"/> searches the type, the user
/// (its ID, email or name, or <c>System</c>) and the entity (its name or table).
/// </summary>
public sealed record AuditListRequest : ListRequest<AuditListItem>
{
    /// <summary>
    /// Only the entries made at or after this time.
    /// </summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>
    /// Only the entries made before this time.
    /// </summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>
    /// Only the entries of this kind.
    /// </summary>
    public AuditType? Type { get; init; }

    /// <summary>
    /// Only the entries of the user or client with this ID, as <see cref="AuditListItem.UserId"/> gives it.
    /// </summary>
    public string? User { get; init; }

    /// <summary>
    /// Only the entries of this entity, by its English name or its table (see <see cref="AuditEntities"/>).
    /// </summary>
    public string? Entity { get; init; }
}
