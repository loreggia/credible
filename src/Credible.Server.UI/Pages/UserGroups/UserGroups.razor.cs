using System.Net.Http.Json;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.UserGroups;

public partial class UserGroups
{
    private readonly List<UserGroup> _items = new List<UserGroup>();

    private string? _searchValue;
    private MudTable<UserGroup> _table = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await GetDataAsync();
    }

    private async Task CreateAsync()
    {
    }

    private async Task DeleteAsync(UserGroup group)
    {
    }

    private async Task EditAsync(UserGroup group)
    {
    }

    private bool Filter(UserGroup group)
    {
        return string.IsNullOrEmpty(_searchValue) ||
               group.Name?.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true ||
               group.Uid?.ToString().Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true;
    }

    private async Task GetDataAsync()
    {
        _items.Clear();
        try
        {
            var response = await HttpClient.GetFromJsonAsync<ListResponse<ListItem>>("UserGroups");
            if (response?.Items != null)
            {
                _items.AddRange(response.Items.Select(i => new UserGroup
                {
                    Uid = i.Uid,
                    Name = i.Name
                }));
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
    }
}
