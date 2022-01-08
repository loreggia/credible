using Credible.Server.UI.Extensions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Components
{
    public partial class IconSelection
    {
        private const int ItemHeight = 32;

        private readonly List<string> _filteredIcons = new();
        private readonly string _id = Guid.NewGuid().ToString("N");

        private bool _isExpanded;
        private IJSObjectReference? _jsModule;
        private string? _searchValue;
        private Virtualize<ListItem> _virtualize = null!;

        [Parameter]
        public object IconsSource { get; set; } = null!;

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
            _jsModule = await JSRuntime.InvokeAsync<IJSObjectReference>("import", "./scripts/components/IconSelection.js");
        }

        protected override void OnInitialized()
        {
            UpdateFilteredIcons();
            base.OnInitialized();
        }

        private bool Filter(string name)
        {
            return string.IsNullOrEmpty(_searchValue) || name.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase);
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

            if (value && SelectedIcon != null && _jsModule != null && IconProvider.IconNames.TryFindIndex(n => n == SelectedIcon, out var index))
            {
                await _jsModule.InvokeVoidAsync("scrollBy", _id, index * ItemHeight);
            }
        }

        private async Task OnSearchValueChanged(string value)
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

        private class ListItem
        {
            public ListItem(string name, string? icon)
            {
                Name = name;
                Icon = icon;
            }

            public string? Icon { get; }
            public string Name { get; }
        }
    }
}
