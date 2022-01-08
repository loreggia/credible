using System.Net.Http.Json;
using Credible.Server.UI.Pages.Users.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.Users;

public partial class Users
{
    private readonly List<User> _items = new List<User>();

    private string? _searchValue;
    private MudTable<User> _table = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await GetDataAsync();
    }

    private async Task CreateAsync()
    {
    }

    private async Task DeleteAsync(User user)
    {
    }

    private async Task EditAsync(User user)
    {
    }

    private bool Filter(User user)
    {
        return string.IsNullOrEmpty(_searchValue) ||
               user.Name?.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true ||
               user.Uid?.ToString().Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true;
    }

    private async Task GetDataAsync()
    {
        _items.Clear();
        try
        {
            var response = await HttpClient.GetFromJsonAsync<ListResponse<ListItem>>("Users");
            if (response?.Items != null)
            {
                _items.AddRange(response.Items.Select(i => new User
                {
                    Uid = i.Uid,
                    Name = i.Name,
                    Email = i.Email
                }));
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
    }
}
