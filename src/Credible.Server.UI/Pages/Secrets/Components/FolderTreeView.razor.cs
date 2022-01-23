using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.Secrets.Components
{
    public partial class FolderTreeView
    {
        private readonly HashSet<Folder> _items = new();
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
                var response = await HttpClient.GetFromJsonAsync<ListResponse<FolderListItem>>("folders");

                if (response?.Items != null)
                {
                    foreach (var folder in response.Items)
                    {
                        _items.Add(new Folder
                        {
                            Uid = folder.Uid,
                            Name = folder.Name,
                            ParentUid = folder.ParentUid,
                            IconName = folder.Icon,
                            Icon = IconProvider.GetIcon(folder.Icon)
                        });
                    }

                    foreach (var folder in _items)
                    {
                        foreach (var child in _items.Where(c => c.ParentUid == folder.Uid))
                        {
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

        private async Task ShowEditDialogAsync(string title, Folder folder)
        {
            var parameters = new DialogParameters
            {
                { nameof(EditFolderDialog.Folder), folder }
            };
            var dialog = DialogService.Show<EditFolderDialog>(title, parameters);
            var result = await dialog.Result;

            if (result.Cancelled)
            {
                return;
            }

            try
            {
                _isLoading = true;
                StateHasChanged();

                HttpResponseMessage response;

                if (folder.Uid == null)
                {
                    var request = new CreateFolderRequest(folder.Name!, folder.ParentUid, folder.IconName);
                    response = await HttpClient.PostAsJsonAsync("Folders", request);
                }
                else
                {
                    var request = new UpdateFolderRequest(folder.Uid.Value, folder.Name!, folder.ParentUid, folder.IconName);
                    response = await HttpClient.PutAsJsonAsync($"Folders/{folder.Uid}", request);
                }

                if (!response.IsSuccessStatusCode)
                {
                    Snackbar.HandleResponse(response);
                    return;
                }

                if (folder.Uid == null)
                {
                    var createResponse = await response.Content.ReadFromJsonAsync<CreateFolderResponse>();
                    if (createResponse != null)
                    {
                        folder.Uid = createResponse.Uid;
                    }
                }

                if (folder.Uid != null && folder.Permissions != null)
                {
                    var permissions = folder
                        .Permissions
                        .Where(p => p.IsChanged)
                        .Select(p => new PermissionUpdateItem(p.ObjectUid, p.Type, p.Level));
                    var permissionsRequest = new UpdateFolderPermissionsRequest(folder.Uid.Value, permissions);
                    response = await HttpClient.PutAsJsonAsync($"Folder/{folder.Uid}/Permissions", permissionsRequest);
                }

                Snackbar.HandleResponse(response);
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
    }
}
