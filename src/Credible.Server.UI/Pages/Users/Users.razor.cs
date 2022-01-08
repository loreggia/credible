using Credible.Server.UI.Pages.Users.Models;
using MudBlazor;

namespace Credible.Server.UI.Pages.Users;

public partial class Users
{
    private readonly List<User> _items = new List<User>();

    private string? _searchValue;
    private MudTable<User> _table = null!;

    protected override async Task OnInitializedAsync()
    {
    }

    private async Task GetData()
    {
        _items.Clear();
    }

    private async Task OnAdd()
    {
    }

    private async Task OnDelete(User user)
    {
    }

    private async Task OnEdit(User user)
    {
    }

    private bool OnFilter(User user)
    {
        return string.IsNullOrEmpty(_searchValue) ||
               user.Name?.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true ||
               user.Uid?.ToString().Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true;
    }
}
