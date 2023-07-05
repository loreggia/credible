using System.Globalization;
using System.Timers;
using System.Windows.Input;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor.Interfaces;
using MudBlazor.Utilities;
using Timer = System.Timers.Timer;

#pragma warning disable BL0007

namespace Credible.Server.UI.Components.TreeView
{
    public partial class TreeViewItem<T> : MudComponentBase, IDisposable
    {
        private readonly List<TreeViewItem<T>> _childItems = new();
        private readonly Converter<T> _converter = new DefaultConverter<T>();
        private readonly Timer _dragExpandTimer;
        private bool _canExpand = true;
        private bool _disabled;
        private bool _isChecked, _isSelected, _isServerLoaded;
        private string? _text;

        public TreeViewItem()
        {
            _dragExpandTimer = new Timer(500);
            _dragExpandTimer.Elapsed += OnDragExpandTimerElapsed;
        }

        [Parameter]
        [Category(CategoryTypes.TreeView.Selecting)]
        public bool Activated
        {
            get => _isSelected;
            set { _ = TreeRoot?.UpdateSelected(this, value); }
        }

        /// <summary>
        /// Called whenever the activated value changed.
        /// </summary>
        [Parameter]
        public EventCallback<bool> ActivatedChanged { get; set; }

        /// <summary>
        /// Content of the item body, if used replaced the text, end text and end icon rendering.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public RenderFragment<TreeViewItem<T>>? BodyContent { get; set; }

        /// <summary>
        /// If false, TreeViewItem will not be able to expand.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public bool CanExpand
        {
            get => _canExpand;
            set => _canExpand = value;
        }

        /// <summary>
        /// Custom checked icon, leave null for default.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Selecting)]
        public string? CheckedIcon { get; set; } = Icons.Material.Filled.CheckBox;

        /// <summary>
        /// Child content of component used to create sub levels.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Data)]
        public RenderFragment? ChildContent { get; set; }

        /// <summary>
        /// Command executed when the user clicks on the CommitEdit Button.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.ClickAction)]
        [Obsolete($"Use {nameof(OnClick)} instead. This will be removed in v7.")]
        public ICommand? Command { get; set; }

        /// <summary>
        /// Content of the item, if used completly replaced the default rendering.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public RenderFragment? Content { get; set; }

        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public CultureInfo Culture { get; set; } = CultureInfo.CurrentCulture;

        /// <summary>
        /// If true, treeviewitem will be disabled.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public bool Disabled
        {
            get => _disabled || (TreeRoot?.Disabled ?? false);
            set => _disabled = value;
        }

        /// <summary>
        /// Icon placed after the text if set.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public string? EndIcon { get; set; }

        /// <summary>
        /// The color of the icon. It supports the theme colors.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public Color EndIconColor { get; set; } = Color.Default;

        /// <summary>
        /// The text at the end of the item.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public string? EndText { get; set; }

        /// <summary>
        /// User class names for the endtext, separated by space.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public string? EndTextClass { get; set; }

        /// <summary>
        /// Tyopography for the endtext.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public Typo EndTextTypo { get; set; } = Typo.body1;

        /// <summary>
        /// Expand or collapse treeview item when it has children. Two-way bindable. Note: if you directly set this to true or false (instead of using
        /// two-way binding) it will force the item's expansion state.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Expanding)]
        public bool Expanded { get; set; }

        /// <summary>
        /// Called whenever expanded changed.
        /// </summary>
        [Parameter]
        public EventCallback<bool> ExpandedChanged { get; set; }

        /// <summary>
        /// The expand/collapse icon.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Expanding)]
        public string? ExpandedIcon { get; set; } = Icons.Material.Filled.ChevronRight;

        /// <summary>
        /// The color of the expand/collapse button. It supports the theme colors.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Expanding)]
        public Color ExpandedIconColor { get; set; } = Color.Default;

        /// <summary>
        /// Icon placed before the text if set.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public string? Icon { get; set; }

        /// <summary>
        /// The color of the icon. It supports the theme colors.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public Color IconColor { get; set; } = Color.Default;

        [Parameter]
        [Category(CategoryTypes.TreeView.Data)]
        public List<T>? Items { get; set; }

        public bool Loading { get; set; }

        /// <summary>
        /// The loading icon.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public string? LoadingIcon { get; set; } = Icons.Material.Filled.Loop;

        /// <summary>
        /// The color of the loading. It supports the theme colors.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public Color LoadingIconColor { get; set; } = Color.Default;

        /// <summary>
        /// Tree item click event.
        /// </summary>
        [Parameter]
        public EventCallback<MouseEventArgs> OnClick { get; set; }

        /// <summary>
        /// Tree item double click event.
        /// </summary>
        [Parameter]
        public EventCallback<MouseEventArgs> OnDoubleClick { get; set; }

        [Parameter]
        [Category(CategoryTypes.TreeView.Selecting)]
        public bool Selected
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value)
                    return;

                _isChecked = value;
                TreeRoot?.UpdateSelectedItems();
                SelectedChanged.InvokeAsync(_isChecked);
            }
        }

        /// <summary>
        /// Called whenever the selected value changed.
        /// </summary>
        [Parameter]
        public EventCallback<bool> SelectedChanged { get; set; }

        /// <summary>
        /// The text to display
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Behavior)]
        public string? Text
        {
            get => string.IsNullOrEmpty(_text) ? _converter.Set(Value) : _text;
            set => _text = value;
        }

        /// <summary>
        /// User class names for the text, separated by space.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public string? TextClass { get; set; }

        public string TextClassname => new CssBuilder("mud-treeview-item-label")
            .AddClass(TextClass)
            .Build();

        /// <summary>
        /// Tyopography for the text.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Appearance)]
        public Typo TextTypo { get; set; } = Typo.body1;

        /// <summary>
        /// Custom unchecked icon, leave null for default.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Selecting)]
        public string? UncheckedIcon { get; set; } = Icons.Material.Filled.CheckBoxOutlineBlank;

        /// <summary>
        /// Value of the treeviewitem. Acts as the displayed text if no text is set.
        /// </summary>
        [Parameter]
        [Category(CategoryTypes.TreeView.Data)]
        public T? Value { get; set; }

        protected internal bool ArrowExpanded
        {
            get => Expanded;
            set
            {
                if (value == Expanded)
                    return;

                Expanded = value;
                ExpandedChanged.InvokeAsync(value);
            }
        }

        protected string Classname => new CssBuilder("mud-treeview-item")
            .AddClass("mud-treeview-select-none", TreeRoot?.ExpandOnDoubleClick == true)
            .AddClass(Class)
            .Build();

        protected string ContentClassname => new CssBuilder("mud-treeview-item-content")
            .AddClass("cursor-pointer", TreeRoot?.IsSelectable == true || TreeRoot?.ExpandOnClick == true && HasChild)
            .AddClass($"mud-treeview-item-selected", _isSelected)
            .Build();

        protected string DropTargetBottomClassname => new CssBuilder("mud-treeview-item-droptarget")
            .AddClass("mud-treeview-droptarget-bottom")
            .Build();

        protected string DropTargetCenterClassname => new CssBuilder("mud-treeview-item-droptarget")
            .AddClass("mud-treeview-droptarget-center")
            .Build();

        protected string DropTargetTopClassname => new CssBuilder("mud-treeview-item-droptarget")
            .AddClass("mud-treeview-droptarget-top")
            .Build();

        protected bool IsChecked
        {
            get => Selected;
            set { _ = SelectItem(value, this); }
        }

        private bool HasChild => ChildContent != null ||
                                 (TreeRoot != null && Items != null && Items.Count != 0) ||
                                 (TreeRoot?.ServerData != null && _canExpand && !_isServerLoaded && (Items == null || Items.Count == 0));

        [CascadingParameter]
        private TreeViewItem<T>? Parent { get; set; }

        [CascadingParameter]
        private TreeView<T>? TreeRoot { get; set; }

        public void Dispose()
        {
            _dragExpandTimer.Dispose();
        }

        /// <summary>
        /// Clear the tree items, and try to reload from server.
        /// </summary>
        public async Task ReloadAsync()
        {
            if (Items != null)
            {
                Items.Clear();
            }
            await TryInvokeServerLoadFunc();

            if (Parent != null)
            {
                Parent.StateHasChanged();
            }
            else if (TreeRoot != null)
            {
                ((IMudStateHasChanged)TreeRoot).StateHasChanged();
            }
        }

        internal IEnumerable<TreeViewItem<T>> GetSelectedItems()
        {
            if (_isChecked)
                yield return this;

            foreach (var treeItem in _childItems)
            {
                foreach (var selected in treeItem.GetSelectedItems())
                {
                    yield return selected;
                }
            }
        }

        internal Task Select(bool value)
        {
            if (_isSelected == value)
                return Task.CompletedTask;

            _isSelected = value;

            StateHasChanged();

            return ActivatedChanged.InvokeAsync(_isSelected);
        }

        internal async Task SelectItem(bool value, TreeViewItem<T>? source = null)
        {
            if (value == _isChecked)
                return;

            _isChecked = value;

            await Task.WhenAll(_childItems.Select(c => c.SelectItem(value, source)));

            StateHasChanged();

            await SelectedChanged.InvokeAsync(_isChecked);

            if (source == this)
            {
                if (TreeRoot != null)
                {
                    await TreeRoot.UpdateSelectedItems();
                }
            }
        }

        internal async Task TryInvokeServerLoadFunc()
        {
            if (Expanded && (Items == null || Items.Count == 0) && _canExpand && TreeRoot?.ServerData != null)
            {
                Loading = true;
                StateHasChanged();

                Items = await TreeRoot.ServerData(Value);

                Loading = false;
                _isServerLoaded = true;

                StateHasChanged();
            }
        }

        protected internal async Task OnItemExpanded(bool expanded)
        {
            if (Expanded != expanded)
            {
                Expanded = expanded;
                await TryInvokeServerLoadFunc();
                await ExpandedChanged.InvokeAsync(expanded);
            }
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender && _isSelected && TreeRoot != null)
            {
                await TreeRoot.UpdateSelected(this, _isSelected);
            }

            await base.OnAfterRenderAsync(firstRender);
        }

        protected override void OnInitialized()
        {
            if (Parent != null)
            {
                Parent.AddChild(this);
            }
            else
            {
                TreeRoot?.AddChild(this);
            }
        }

        protected async Task OnItemClicked(MouseEventArgs ev)
        {
            if (HasChild && (TreeRoot?.ExpandOnClick ?? false))
            {
                Expanded = !Expanded;
                await TryInvokeServerLoadFunc();
                await ExpandedChanged.InvokeAsync(Expanded);
            }

            if (Disabled)
            {
                return;
            }

            if (TreeRoot?.IsSelectable ?? false)
            {
                await TreeRoot.UpdateSelected(this, !_isSelected);
            }

            await OnClick.InvokeAsync(ev);
#pragma warning disable CS0618
            if (Command?.CanExecute(Value) ?? false)
            {
                Command.Execute(Value);
            }
#pragma warning restore CS0618
        }

        protected async Task OnItemDoubleClicked(MouseEventArgs ev)
        {
            if (HasChild && (TreeRoot?.ExpandOnDoubleClick ?? false))
            {
                Expanded = !Expanded;
                await TryInvokeServerLoadFunc();
                await ExpandedChanged.InvokeAsync(Expanded);
            }

            if (Disabled)
            {
                return;
            }

            if (TreeRoot?.IsSelectable ?? false)
            {
                await TreeRoot.UpdateSelected(this, !_isSelected);
            }

            await OnDoubleClick.InvokeAsync(ev);
        }

        private void AddChild(TreeViewItem<T> item) => _childItems.Add(item);

        private void OnDragEnd()
        {
            if (TreeRoot != null)
            {
                TreeRoot.SetDraggingItem(null);
            }
        }

        private void OnDragEnterCenter()
        {
            _dragExpandTimer.Start();
        }

        private void OnDragExpandTimerElapsed(object? sender, ElapsedEventArgs e)
        {
            Expanded = true;
            StateHasChanged();
        }

        private void OnDragLeaveCenter()
        {
            _dragExpandTimer.Stop();
        }

        private void OnDragStart(DragEventArgs e)
        {
            if (TreeRoot != null)
            {
                TreeRoot.SetDraggingItem(this);
            }
        }

        private void OnDropBottom()
        {
            TreeRoot?.OnDrop(this, DropTarget.After);
        }

        private void OnDropCenter()
        {
            TreeRoot?.OnDrop(this, DropTarget.Child);
        }

        private void OnDropTop()
        {
            TreeRoot?.OnDrop(this, DropTarget.Before);
        }
    }
}
