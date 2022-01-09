using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.UserGroups;

public partial class UserGroups
{
    private string? _searchValue;
    private MudTable<UserGroup> _table = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    private async Task CreateAsync()
    {
    }

    private async Task DeleteAsync(UserGroup group)
    {
    }

    private async Task EditAsync(UserGroup group)
    {
    }

    private async Task<TableData<UserGroup>> GetDataAsync(TableState tableState)
    {
        var result = new TableData<UserGroup>();

        try
        {
            var request = new ListRequest<ListItem>(tableState.Page, tableState.PageSize, _searchValue);
            var response = await HttpClient.GetFromJsonAsync<ListResponse<ListItem>>("UserGroups", request);
            if (response?.Items != null)
            {
                result.Items = response
                    .Items
                    .Select(i => new UserGroup { Uid = i.Uid, Name = i.Name })
                    .ToList();
                result.TotalItems = (int)response.TotalCount;
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }

        return result;
    }

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }
}
