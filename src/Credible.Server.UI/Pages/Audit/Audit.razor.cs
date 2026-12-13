using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Audit;

public partial class Audit
{
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private FluentDataGrid<AuditListItem> _grid = null!;
    private string? _searchValue;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    private static bool HasAffectedColumns(AuditListItem item)
    {
        return !string.IsNullOrEmpty(item.AffectedColumns) && item.AffectedColumns != "[]";
    }

    private static bool HasDetails(AuditListItem item)
    {
        return !string.IsNullOrEmpty(item.PrimaryKey)
            || HasAffectedColumns(item)
            || !string.IsNullOrEmpty(item.OldValues)
            || !string.IsNullOrEmpty(item.NewValues);
    }

    private Task CollapseAllAsync() => _grid.CollapseAllRowDetailsAsync();

    private Task ExpandAllAsync() => _grid.ExpandAllRowDetailsAsync();

    private async ValueTask<GridItemsProviderResult<AuditListItem>> GetDataAsync(
        GridItemsProviderRequest<AuditListItem> gridRequest
    )
    {
        try
        {
            var request = new AuditListRequest
            {
                Filter = _searchValue,
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
            };
            var response = await HttpClient.GetFromJsonAsync(
                "Audit",
                request,
                GeneratedJsonContext.Default.ListResponseAuditListItem,
                gridRequest.CancellationToken
            );

            if (response != null)
            {
                return response.Items.ToGridResult(response.TotalCount);
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }

        return GridRequestExtensions.EmptyGridResult<AuditListItem>();
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }
}
