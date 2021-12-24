using MediatR;

namespace Credible.Shared.Models.Clients;

public sealed record ListRequest(int? Count = null, int? Offset = null) : IRequest<ListResponse>;

public sealed record ListResponse(long TotalCount, IEnumerable<ListResponse.Item> Items)
    : ListResponse<ListResponse.Item>(TotalCount, Items)
{
    public sealed record Item(string Id, string ClientId, string? Name);
}