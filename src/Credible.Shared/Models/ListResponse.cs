namespace Credible.Shared.Models;

public record ListResponse<T>(long TotalCount, IEnumerable<T> Items);
