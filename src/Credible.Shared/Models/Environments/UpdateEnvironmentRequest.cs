namespace Credible.Shared.Models.Environments;

public sealed record UpdateEnvironmentRequest(Guid Uid, string Name, string? Description, int SortOrder);
