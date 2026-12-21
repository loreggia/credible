using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class FolderTreeView
{
    private static readonly Icon DefaultIcon = new Icons.Regular.Size20.Folder();

    private readonly List<Folder> _items = [];
    private Folder? _dragging;
    private Folder? _dropTarget;
    private bool _isLoading;
    private bool _isOverRoot;
    private Guid? _shownFolderId;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IconProvider IconProvider { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    [Parameter]
    public Guid? SelectedFolderId { get; set; }

    [Parameter]
    public EventCallback<Guid?> SelectedFolderIdChanged { get; set; }

    /// <summary>
    /// Called with whether the selected folder's contents can be shown: false for a folder that's listed only as
    /// the parent of one the user has a permission on.
    /// </summary>
    [Parameter]
    public EventCallback<bool> SelectedFolderAccessibleChanged { get; set; }

    private IEnumerable<Folder> RootFolders => _items.Where(f => f.Parent == null);

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        await GetDataAsync();
    }

    protected override void OnParametersSet()
    {
        // a folder selected from outside, e.g. a search result, is shown too
        if (SelectedFolderId != _shownFolderId)
        {
            _shownFolderId = SelectedFolderId;
            ExpandSelected();
        }
    }

    /// <summary>
    /// Expands the folders above the selected one, so it's shown.
    /// </summary>
    private void ExpandSelected()
    {
        var selected = _items.FirstOrDefault(f => f.Uid == SelectedFolderId);
        for (var parent = selected?.Parent; parent != null; parent = parent.Parent)
        {
            parent.IsExpanded = true;
        }
    }

    /// <summary>
    /// Whether <paramref name="folder" /> can be moved into <paramref name="target" />: both must be writable, and a
    /// folder can't be moved into itself or one of its subfolders.
    /// </summary>
    private static bool CanDrop(Folder? folder, Folder target)
    {
        if (folder == null || folder == target || folder.Parent == target || !folder.AllowEdit || !target.AllowEdit)
        {
            return false;
        }

        for (var parent = target.Parent; parent != null; parent = parent.Parent)
        {
            if (parent == folder)
            {
                return false;
            }
        }

        return true;
    }

    private async Task ChangeSelectedIdAsync(string? id)
    {
        var uid = Guid.TryParse(id, out var value) ? value : (Guid?)null;
        if (uid == SelectedFolderId)
        {
            return;
        }

        SelectedFolderId = uid;
        var accessible = IsSelectedAccessible();
        if (!accessible)
        {
            // there's nothing to show but its subfolders
            _items.First(f => f.Uid == uid).IsExpanded = true;
        }

        // a folder without access is reported before it's selected and one with access after, so the contents of
        // neither are loaded while the selection and its access don't match
        if (!accessible)
        {
            await SelectedFolderAccessibleChanged.InvokeAsync(false);
        }

        await SelectedFolderIdChanged.InvokeAsync(uid);

        if (accessible)
        {
            await SelectedFolderAccessibleChanged.InvokeAsync(true);
        }
    }

    private bool IsSelectedAccessible() =>
        _items.FirstOrDefault(f => f.Uid == SelectedFolderId) is not { IsAccessible: false };

    private void CollapseAll()
    {
        foreach (var folder in _items)
        {
            folder.IsExpanded = false;
        }
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync("New folder", new Folder());
    }

    private async Task EditAsync(Folder folder)
    {
        await ShowEditDialogAsync("Edit folder", folder);
    }

    private void ExpandAll()
    {
        foreach (var folder in _items)
        {
            folder.IsExpanded = true;
        }
    }

    private async Task GetDataAsync()
    {
        _isLoading = true;
        StateHasChanged();

        // keep the expanded folders expanded after reloading
        var expanded = _items.Where(f => f.IsExpanded).Select(f => f.Uid).ToHashSet();
        _items.Clear();

        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "folders",
                GeneratedJsonContext.Default.ListResponseFolderListItem
            );

            if (response?.Items != null)
            {
                foreach (var folder in response.Items)
                {
                    _items.Add(
                        new Folder
                        {
                            Uid = folder.Uid,
                            Name = folder.Name,
                            ParentUid = folder.ParentUid,
                            IconName = folder.Icon,
                            SortOrder = folder.SortOrder,
                            AllowEdit = folder.Permission == PermissionLevel.Write,
                            IsAccessible = folder.Permission != PermissionLevel.None,
                            IsExpanded = expanded.Contains(folder.Uid),
                        }
                    );
                }

                foreach (var folder in _items)
                {
                    foreach (var child in _items.Where(c => c.ParentUid == folder.Uid))
                    {
                        child.Parent = folder;
                        folder.Children.Add(child);
                    }
                }

                // the selected folder is shown, e.g. when it's opened from a link
                ExpandSelected();
                await SelectedFolderAccessibleChanged.InvokeAsync(IsSelectedAccessible());
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>
    /// Moves a folder into another one, or to the top level.
    /// </summary>
    /// <param name="folder">The dragged folder.</param>
    /// <param name="target">The new parent, or <c>null</c> for the top level.</param>
    private async Task MoveAsync(Folder? folder, Folder? target)
    {
        OnDragEnd();

        if (folder?.Uid == null || folder.Name == null)
        {
            return;
        }

        if (target != null ? !CanDrop(folder, target) : folder.Parent == null)
        {
            if (!folder.AllowEdit || target is { AllowEdit: false })
            {
                await Notifications.ShowErrorAsync("Insufficient permissions.");
            }

            return;
        }

        try
        {
            _isLoading = true;

            var request = new UpdateFolderRequest(folder.Uid.Value, folder.Name, target?.Uid, folder.IconName, 0);
            using var response = await HttpClient.PutAsJsonAsync(
                $"Folders/{folder.Uid}",
                request,
                GeneratedJsonContext.Default.UpdateFolderRequest
            );
            await Notifications.HandleResponseAsync(response);

            if (target != null)
            {
                target.IsExpanded = true;
            }
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
        finally
        {
            _isLoading = false;
        }

        await GetDataAsync();
    }

    private void OnDragEnd()
    {
        _dragging = null;
        _dropTarget = null;
        _isOverRoot = false;
    }

    private async Task ShowEditDialogAsync(string title, Folder folder)
    {
        var result = await DialogService.ShowDrawerAsync<EditFolderDialog>(options =>
        {
            options.Header.Title = title;
            options.Alignment = DialogAlignment.End;
            options.Size = DialogSize.Medium;
            options.Parameters.Add(nameof(EditFolderDialog.Folder), folder);
        });

        if (!result.Cancelled)
        {
            await GetDataAsync();
        }
    }
}
