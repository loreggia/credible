namespace Credible.Shared.Models;

public sealed record ErrorResponse(string Message, params ErrorDetail[] Details);

public sealed record ErrorDetail(string Description, string? PropertyName = null);
