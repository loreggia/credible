namespace Credible.Shared.Models.Secrets;

public sealed record GetSecretResponse(Guid Uid, string Name, string? Value);
