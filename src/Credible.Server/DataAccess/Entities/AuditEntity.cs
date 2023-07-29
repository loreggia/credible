namespace Credible.Server.DataAccess.Entities;

public class AuditEntity
{
    public string? AffectedColumns { get; set; }
    public required DateTimeOffset Date { get; set; }
    public required long Id { get; set; }
    public string? NewValues { get; set; }
    public string? OldValues { get; set; }
    public string? PrimaryKey { get; set; }
    public string? Table { get; set; }
    public required string Type { get; set; }
    public required string UserId { get; set; }
}
