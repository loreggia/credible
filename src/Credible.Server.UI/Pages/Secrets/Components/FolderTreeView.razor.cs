using System.Net.Http.Json;
using Credible.Server.UI.Components.TreeView;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class FolderTreeView
{
    private readonly List<Folder> _items = [];
    private bool _isLoading;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IconProvider IconProvider { get; set; } = null!;

    [Parameter]
    public Guid? SelectedFolderId { get; set; }

    [Parameter]
    public EventCallback<Guid?> SelectedFolderIdChanged { get; set; }

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        await GetDataAsync();
    }

    private async Task ChangeSelectedValueAsync(Folder? folder)
    {
        if (folder != null)
        {
            folder.IsSelected = true;
        }
        await SelectedFolderIdChanged.InvokeAsync(folder?.Uid);
    }

    private void CollapseAll()
    {
        foreach (var folder in _items)
        {
            folder.IsExpanded = false;
        }
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync("New Folder", new Folder());
        await GetDataAsync();
    }

    private async Task EditAsync(Folder folder)
    {
        await ShowEditDialogAsync("Edit Folder", folder);
        await GetDataAsync();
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

        _items.Clear();

        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "folders",
                GeneratedJsonContext.Web.ListResponseFolderListItem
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
                            Icon = IconProvider.GetIcon(folder.Icon),
                            SortOrder = folder.SortOrder,
                            AllowEdit = folder.Permission == PermissionLevel.Write,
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
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex)
        {
            Snackbar.HandleException(ex);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void OnItemDropped(DropEventArgs<Folder> args)
    {
        try
        {
            if (
                !args.DroppedItem.AllowEdit || args is { Target: DropTargetRelation.Child, TargetItem.AllowEdit: false }
            )
            {
                Snackbar.Add("Insufficient permissions.", Severity.Error);
                return;
            }

            // remove from old parent
            if (args.DroppedItem.Parent != null)
            {
                args.DroppedItem.Parent.Children.Remove(args.DroppedItem);
            }
            else
            {
                _items.Remove(args.DroppedItem);
            }

            // set target parent
            args.DroppedItem.Parent = args.Target switch
            {
                DropTargetRelation.Child => args.TargetItem,
                _ => args.TargetItem.Parent,
            };
            args.DroppedItem.ParentUid = args.DroppedItem.Parent?.Uid;

            // insert into target list
            var targetList = args.Target switch
            {
                DropTargetRelation.Child => args.TargetItem.Children,
                _ => args.TargetItem.Parent?.Children,
            } ?? _items;

            var targetIndex = args.Target switch
            {
                DropTargetRelation.Before => targetList.IndexOf(args.TargetItem) - 1,
                DropTargetRelation.After => targetList.IndexOf(args.TargetItem) + 1,
                _ => 0,
            };

            if (targetIndex < 0)
            {
                targetIndex = 0;
            }
            else if (targetIndex >= targetList.Count)
            {
                targetIndex = targetList.Count;
            }

            targetList.Insert(targetIndex, args.DroppedItem);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
        // todo save
    }

    private async Task ShowEditDialogAsync(string title, Folder folder)
    {
        var parameters = new DialogParameters { { nameof(EditFolderDialog.Folder), folder } };
        var dialog = await DialogService.ShowAsync<EditFolderDialog>(title, parameters);
        var result = await dialog.Result;

        if (result is not { Canceled: true })
        {
            await GetDataAsync();
        }
    }
}
