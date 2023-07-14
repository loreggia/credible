namespace Credible.Shared.Models.Audit;

public record AuditListItem(
    DateTimeOffset Date,
    string Type,
    string UserId,
    string? Table,
    string? PrimaryKey,
    string? AffectedColumns,
    string? OldValues,
    string? NewValues
);
