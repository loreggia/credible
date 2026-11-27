namespace Credible.Shared.Models.Environments;

public sealed record CreateEnvironmentRequest(string Name, string? Description, int SortOrder);
