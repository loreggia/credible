namespace Credible.Shared.Models;

public interface IListRequest
{
    string? Filter { get; }
    int? PageIndex { get; }
    int? PageSize { get; }
}
