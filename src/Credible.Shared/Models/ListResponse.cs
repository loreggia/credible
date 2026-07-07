namespace Credible.Shared.Models;

public record ListResponse<T>(long TotalCount, IReadOnlyList<T> Items);
