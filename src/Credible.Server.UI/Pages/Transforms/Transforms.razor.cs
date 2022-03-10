using Credible.Server.UI.Pages.Transforms.Models;
using MudBlazor;

namespace Credible.Server.UI.Pages.Transforms;

public partial class Transforms
{
    private string? _searchValue;
    private MudTable<Transform> _table = null!;

    private async Task CreateAsync()
    {
    }

    private async Task DeleteAsync(Transform transform)
    {
    }

    private async Task EditAsync(Transform transform)
    {
    }

    private async Task<TableData<Transform>> GetDataAsync(TableState state)
    {
        var result = new TableData<Transform>();

        return result;
    }

    private async Task SearchValueChangedAsync()
    {
    }
}
