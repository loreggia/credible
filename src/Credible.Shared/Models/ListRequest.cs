using MediatR;

namespace Credible.Shared.Models;

public abstract record ListRequest<T> : IRequest<ListResponse<T>>, IListRequest
{
    protected ListRequest()
    {
    }

    protected ListRequest(int? pageIndex, int? pageSize, string? filter)
    {
        PageIndex = pageIndex;
        PageSize = pageSize;
        Filter = filter;
    }

    public string? Filter { get; init; }
    public int? PageIndex { get; init; }
    public int? PageSize { get; init; }
}
