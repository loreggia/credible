using Credible.Shared.Extensions;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Components;

public partial class IconSelection : IAsyncDisposable
{
    private const int ItemHeight = 32;
    private static readonly Icon DefaultIcon = new Icons.Regular.Size20.Folder();

    private readonly List<string> _filteredIcons = [];
    private readonly string _id = Guid.NewGuid().ToString("N");

    private bool _isExpanded;
    private IJSObjectReference? _jsModule;
    private string? _searchValue;
    private Virtualize<ListItem> _virtualize = null!;

    [Inject]
    public IconProvider IconProvider { get; set; } = null!;

    [Inject]
    public IJSRuntime JsRuntime { get; set; } = null!;

    [Parameter]
    public string? SelectedIcon { get; set; }

    [Parameter]
    public EventCallback<string?> SelectedIconChanged { get; set; }

    public async ValueTask DisposeAsync()
    {
        if (_jsModule != null)
        {
            await _jsModule.DisposeAsync();
        }
        GC.SuppressFinalize(this);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _jsModule = await JsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/components/IconSelection.js");
        }
        catch (JSException)
        {
            // Only used to scroll to the selected icon; the selection itself works without it.
        }
    }

    protected override void OnInitialized()
    {
        UpdateFilteredIcons();
        base.OnInitialized();
    }

    private bool Filter(string name)
    {
        return string.IsNullOrEmpty(_searchValue)
            || name.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase);
    }

    private ValueTask<ItemsProviderResult<ListItem>> ItemsProvider(ItemsProviderRequest request)
    {
        var items = _filteredIcons
            .Skip(request.StartIndex)
            .Take(request.Count)
            .Select(name => new ListItem(name, IconProvider.GetIcon(name)));
        return ValueTask.FromResult(new ItemsProviderResult<ListItem>(items, _filteredIcons.Count));
    }

    private async Task OnClick(string iconName)
    {
        await SelectedIconChanged.InvokeAsync(iconName);
    }

    private async Task OnIsExpandedChanged(bool value)
    {
        _isExpanded = value;

        if (
            value
            && SelectedIcon != null
            && _jsModule != null
            && IconProvider.IconNames.TryFindIndex(n => n == SelectedIcon, out var index)
        )
        {
            try
            {
                await _jsModule.InvokeVoidAsync("scrollBy", _id, index * ItemHeight);
            }
            catch (JSException)
            {
                // Scrolling to the selected icon is cosmetic only.
            }
        }
    }

    private async Task OnSearchValueChanged(string? value)
    {
        _searchValue = value;
        UpdateFilteredIcons();
        await _virtualize.RefreshDataAsync();
    }

    private void UpdateFilteredIcons()
    {
        _filteredIcons.Clear();
        _filteredIcons.AddRange(IconProvider.IconNames.Where(Filter));
    }

    private sealed class ListItemComparer : IEqualityComparer<ListItem>
    {
        public static readonly ListItemComparer Instance = new();

        public bool Equals(ListItem? x, ListItem? y) => x?.Name == y?.Name;

        public int GetHashCode(ListItem obj) => obj.Name.GetHashCode(StringComparison.Ordinal);
    }

    private class ListItem
    {
        public ListItem(string name, Icon? icon)
        {
            Name = name;
            Icon = icon;
        }

        public Icon? Icon { get; }
        public string Name { get; }
    }
}
