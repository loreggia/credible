using Credible.Server.UI.Pages.Audit.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Audit;

public partial class Audit
{
    private string? _searchValue;
    private MudTable<AuditModel> _table = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    private void CollapseAll()
    {
        foreach (var item in _table.FilteredItems)
        {
            item.ShowDetails = false;
        }
    }

    private void ExpandAll()
    {
        foreach (var item in _table.FilteredItems)
        {
            item.ShowDetails = true;
        }
    }

    private async Task<TableData<AuditModel>> GetDataAsync(TableState state, CancellationToken ct)
    {
        var result = new TableData<AuditModel>();

        try
        {
            var request = new AuditListRequest
            {
                Filter = _searchValue,
                PageIndex = state.Page,
                PageSize = state.PageSize,
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<AuditListItem>>("Audit", request, ct);

            if (response != null)
            {
                result.TotalItems = (int)response.TotalCount;
                result.Items = response.Items.Select(x => new AuditModel(x)).ToList();
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }

        return result;
    }

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }

    private void ShowDetails(AuditModel model, bool value)
    {
        model.ShowDetails = value;
    }
}
