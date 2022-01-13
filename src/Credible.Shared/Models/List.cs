using MediatR;

namespace Credible.Shared.Models;

public record ListRequest<T>(int? PageIndex = null, int? PageSize = null, string? Filter = null) : IRequest<ListResponse<T>>, IListRequest;
public record ListResponse<T>(long TotalCount, IEnumerable<T> Items);
