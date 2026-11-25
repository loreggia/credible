using System.Diagnostics.CodeAnalysis;
using Credible.Server.UI.Extensions;
using MudBlazor.Utilities;

namespace Credible.Server.UI.Components.TreeView;

public partial class TreeView<T> : MudComponentBase
{
    private List<TreeViewItem<T>> _childItems = [];
    private TreeViewItem<T>? _draggingItem;
    private TreeViewItem<T>? _selectedValue;
    private HashSet<TreeViewItem<T>>? _selectedValues;

    public TreeView()
    {
        TreeRoot = this;
    }

    [ExcludeFromCodeCoverage]
    [Obsolete("Use SelectedValueChanged instead.", true)]
    [Parameter]
    public EventCallback<T> ActivatedValueChanged
    {
        get => SelectedValueChanged;
        set => SelectedValueChanged = value;
    }

    [ExcludeFromCodeCoverage]
    [Obsolete("TreeView now automaticly activates when using SelectedValue.", true)]
    [Parameter]
    public bool CanActivate { get; set; }

    /// <summary>
    /// Hover effect for item's on mouse-over.
    /// </summary>
    [ExcludeFromCodeCoverage]
    [Obsolete("Use Hover instead.", true)]
    [Parameter]
    public bool CanHover
    {
        get => Hover;
        set => Hover = value;
    }

    /// <summary>
    /// if true, multiple values can be selected via checkboxes which are automatically shown in the tree view.
    /// </summary>
    [ExcludeFromCodeCoverage]
    [Obsolete("Use MultiSelection instead.", true)]
    [Parameter]
    public bool CanSelect
    {
        get => MultiSelection;
        set => MultiSelection = value;
    }

    /// <summary>
    /// Check box color if multiselection is used.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Selecting)]
    public Color CheckBoxColor { get; set; }

    /// <summary>
    /// Child content of component.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Data)]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// The color of the selected treeviewitem.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Selecting)]
    public Color Color { get; set; } = Color.Primary;

    /// <summary>
    /// If true, compact vertical padding will be applied to all treeview items.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Appearance)]
    public bool Dense { get; set; }

    /// <summary>
    /// If true, treeview will be disabled and all its childitems.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Behavior)]
    public bool Disabled { get; set; }

    /// <summary>
    /// Gets the currently dragged item during a drag &amp; drop operation.
    /// </summary>
    public TreeViewItem<T>? DraggingItem => _draggingItem;

    /// <summary>
    /// If true, clicking anywhere on the item will expand it, if it has childs.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.ClickAction)]
    public bool ExpandOnClick { get; set; }

    /// <summary>
    /// If true, double clicking anywhere on the item will expand it, if it has childs.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.ClickAction)]
    public bool ExpandOnDoubleClick { get; set; }

    /// <summary>
    /// Setting a height will allow to scroll the treeview. If not set, it will try to grow in height. You can set this to any CSS value that the
    /// attribute 'height' accepts, i.e. 500px.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Appearance)]
    public string? Height { get; set; }

    /// <summary>
    /// Hover effect for item's on mouse-over.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Appearance)]
    public bool Hover { get; set; }

    /// <summary>
    /// Called after a drag &amp; drop operation.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Behavior)]
    public EventCallback<DropEventArgs<T>> ItemDropped { get; set; }

    [Parameter]
    [Category(CategoryTypes.TreeView.Data)]
    public List<T>? Items { get; set; }

    /// <summary>
    /// ItemTemplate for rendering children.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Data)]
    public RenderFragment<T>? ItemTemplate { get; set; }

    /// <summary>
    /// Setting a maximum height will allow to scroll the treeview. If not set, it will try to grow in height. You can set this to any CSS value that
    /// the attribute 'height' accepts, i.e. 500px.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Appearance)]
    public string? MaxHeight { get; set; }

    /// <summary>
    /// if true, multiple values can be selected via checkboxes which are automatically shown in the tree view.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Selecting)]
    public bool MultiSelection { get; set; }

    /// <summary>
    /// Called whenever the selected value changed.
    /// </summary>
    [Parameter]
    public EventCallback<T> SelectedValueChanged { get; set; }

    /// <summary>
    /// Called whenever the selectedvalues changed.
    /// </summary>
    [Parameter]
    public EventCallback<HashSet<T>> SelectedValuesChanged { get; set; }

    [Parameter]
    [Category(CategoryTypes.TreeView.Data)]
    public Func<T?, Task<List<T>>>? ServerData { get; set; }

    /// <summary>
    /// Setting a width the treeview. You can set this to any CSS value that the attribute 'height' accepts, i.e. 500px.
    /// </summary>
    [Parameter]
    [Category(CategoryTypes.TreeView.Appearance)]
    public string? Width { get; set; }

    internal bool IsSelectable { get; private set; }

    protected string Classname =>
        new CssBuilder("mud-treeview")
            .AddClass("mud-treeview-dense", Dense)
            .AddClass("mud-treeview-hover", Hover)
            .AddClass($"mud-treeview-selected-{Color.ToDescriptionString()}")
            .AddClass($"mud-treeview-checked-{CheckBoxColor.ToDescriptionString()}")
            .AddClass(Class)
            .Build();

    protected string Stylename =>
        new StyleBuilder()
            .AddStyle("width", Width, !string.IsNullOrWhiteSpace(Width))
            .AddStyle("height", Height, !string.IsNullOrWhiteSpace(Height))
            .AddStyle("max-height", MaxHeight, !string.IsNullOrWhiteSpace(MaxHeight))
            .AddStyle(Style)
            .Build();

    [CascadingParameter]
    private TreeView<T>? TreeRoot { get; set; }

    public async Task Select(TreeViewItem<T> item, bool isSelected = true)
    {
        await UpdateSelected(item, isSelected);
    }

    internal void AddChild(TreeViewItem<T> item) => _childItems.Add(item);

    internal async Task OnDrop(TreeViewItem<T> item, DropTargetRelation dropTarget)
    {
        var draggingItem = DraggingItem;

        if (draggingItem == null || draggingItem.Value == null || item.Value == null)
        {
            return;
        }

        SetDraggingItem(null);

        var args = new DropEventArgs<T>(draggingItem.Value, item.Value, dropTarget);
        await ItemDropped.InvokeAsync(args);
    }

    /// <summary>
    /// Sets the currently dragged item.
    /// </summary>
    internal void SetDraggingItem(TreeViewItem<T>? item)
    {
        _draggingItem = item;
        // force rerender to render drop targets on items
        StateHasChanged();
    }

    internal async Task UpdateSelected(TreeViewItem<T> item, bool requestedValue)
    {
        if ((_selectedValue == item && requestedValue) || (_selectedValue != item && !requestedValue))
            return;

        if (_selectedValue == item && !requestedValue)
        {
            _selectedValue = default;
            await item.Select(requestedValue);
            await SelectedValueChanged.InvokeAsync(default);
            return;
        }

        if (_selectedValue != null)
        {
            await _selectedValue.Select(false);
        }

        _selectedValue = item;
        await item.Select(requestedValue);
        await SelectedValueChanged.InvokeAsync(item.Value);
    }

    internal Task UpdateSelectedItems()
    {
        _selectedValues ??= [];

        //collect selected items
        _selectedValues.Clear();
        foreach (var item in _childItems)
        {
            foreach (var selectedItem in item.GetSelectedItems())
            {
                _selectedValues.Add(selectedItem);
            }
        }

        return SelectedValuesChanged.InvokeAsync([
            .. _selectedValues.Where(i => i.Value != null).Select(i => i.Value!),
        ]);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && TreeRoot == this)
        {
            await UpdateSelectedItems();
        }
        await base.OnAfterRenderAsync(firstRender);
    }

    protected override void OnInitialized()
    {
        IsSelectable = SelectedValueChanged.HasDelegate;
    }
}
