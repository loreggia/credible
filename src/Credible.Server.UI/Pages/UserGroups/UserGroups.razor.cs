using Credible.Server.UI.Pages.UserGroups.Models;
using MudBlazor;

namespace Credible.Server.UI.Pages.UserGroups;

public partial class UserGroups
{
    private readonly List<UserGroup> _items = new List<UserGroup>();

    private string? _searchValue;
    private MudTable<UserGroup> _table = null!;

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

    private async Task OnDelete(UserGroup group)
    {
    }

    private async Task OnEdit(UserGroup group)
    {
    }

    private bool OnFilter(UserGroup group)
    {
        return string.IsNullOrEmpty(_searchValue) ||
               group.Name?.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true ||
               group.Uid?.ToString().Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase) == true;
    }
}
