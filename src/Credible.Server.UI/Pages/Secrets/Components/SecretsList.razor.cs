using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Transforms.Components;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Pages.Secrets.Components;

/// <summary>
/// The secrets and transforms of a folder.
/// </summary>
public partial class SecretsList : IAsyncDisposable
{
    private IJSObjectReference? _fileDownloadModule;
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private Guid? _environmentUid;
    private bool _expiringOnly;
    private FluentDataGrid<FolderItem>? _grid;
    private bool _isLoading;
    private FolderItem? _openedItem;
    private Guid? _prevFolderId;
    private string? _searchValue;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Parameter]
    public Guid? FolderUid { get; set; }

    /// <summary>
    /// Whether the folder's contents can be shown: false for a folder that's listed only as the parent of one the
    /// user has a permission on.
    /// </summary>
    [Parameter]
    public bool IsAccessible { get; set; } = true;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IJSRuntime JsRuntime { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    /// <summary>
    /// An item of the folder to open in its editor, e.g. a search result. Only its uid and type are used.
    /// </summary>
    [Parameter]
    public FolderItem? OpenItem { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        if (FolderUid != _prevFolderId)
        {
            _prevFolderId = FolderUid;
            await _pagination.SetCurrentPageIndexAsync(0);
            await RefreshAsync();
        }

        if (OpenItem != null && OpenItem != _openedItem)
        {
            _openedItem = OpenItem;
            // the dialog's task ends when it's closed, so the list renders meanwhile
            _ = InvokeAsync(() => EditAsync(OpenItem));
        }

        await base.OnParametersSetAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_fileDownloadModule != null)
        {
            await _fileDownloadModule.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync("Create Secret", null, SecretKind.Value);
    }

    /// <summary>
    /// Downloads the file of a file secret in the list's environment.
    /// </summary>
    private async Task DownloadAsync(FolderItem secret)
    {
        try
        {
            _isLoading = true;
            StateHasChanged();

            // the module is only needed by lists with file secrets, so it's imported on the first download
            _fileDownloadModule ??= await JsRuntime.InvokeAsync<IJSObjectReference>("import", SecretFiles.ModulePath);

            var environment = await GetEnvironmentNameAsync();
            await SecretFiles.DownloadAsync(
                HttpClient,
                _fileDownloadModule,
                secret.Uid,
                environment,
                null,
                secret.File?.FileName ?? secret.Name
            );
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

    private async Task EnvironmentChangedAsync(Guid? environmentUid)
    {
        _environmentUid = environmentUid;
        await RefreshAsync();
    }

    private async Task ExpiringOnlyChangedAsync(bool expiringOnly)
    {
        _expiringOnly = expiringOnly;
        await _pagination.SetCurrentPageIndexAsync(0);
        await RefreshAsync();
    }

    private async Task DeleteAsync(FolderItem item)
    {
        var isTransform = item.Type == FolderItemType.Transform;
        var confirmed = await DialogService.ConfirmAsync(
            isTransform ? "Delete Transform" : "Delete Secret",
            $"Are you sure you want to delete the {(isTransform ? "transform" : "secret")} '{item.Name}'?",
            "Delete"
        );

        if (!confirmed)
        {
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            using var response = await HttpClient.DeleteAsync(
                isTransform ? $"Transforms/{item.Uid}" : $"Secrets/{item.Uid}"
            );
            await Notifications.HandleResponseAsync(response);

            await RefreshAsync();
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

    private async Task EditAsync(FolderItem item)
    {
        switch (item.Type)
        {
            case FolderItemType.Transform:
                await ShowTransformDialogAsync("Edit Transform", item.Uid);
                break;
            case FolderItemType.File:
                await ShowEditDialogAsync("Edit File", item.Uid, SecretKind.File);
                break;
            default:
                await ShowEditDialogAsync("Edit Secret", item.Uid, SecretKind.Value);
                break;
        }
    }

    /// <summary>
    /// The environment whose value a row shows: the list's environment if the secret overrides it, else the default.
    /// </summary>
    private async Task<string?> GetValueEnvironmentAsync(FolderItem item) =>
        item.ValueSource == SecretValueSource.Override ? await GetEnvironmentNameAsync() : null;

    private async Task RevokeAsync(FolderItem item)
    {
        var environment = await GetValueEnvironmentAsync(item);
        await DialogService.ShowDialogAsync<RevokeSecretDialog>(options =>
        {
            options.Header.Title = $"Revoke {item.Name}";
            options.Parameters.Add(nameof(RevokeSecretDialog.SecretUid), item.Uid);
            options.Parameters.Add(nameof(RevokeSecretDialog.SecretName), item.Name);
            options.Parameters.Add(nameof(RevokeSecretDialog.Environment), environment);
        });
        await RefreshAsync();
    }

    private async Task UnrevokeAsync(FolderItem item)
    {
        try
        {
            _isLoading = true;
            StateHasChanged();

            var request = new UnrevokeSecretValueRequest(item.Uid, await GetValueEnvironmentAsync(item));
            using var response = await HttpClient.PostAsJsonAsync(
                $"Secrets/{item.Uid}/Unrevoke",
                request,
                GeneratedJsonContext.Default.UnrevokeSecretValueRequest
            );
            await Notifications.HandleResponseAsync(response);

            await RefreshAsync();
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

    private async Task CreateTransformAsync()
    {
        await ShowTransformDialogAsync("Create Transform", null);
    }

    private async Task<string?> GetEnvironmentNameAsync()
    {
        if (_environmentUid is not { } uid)
        {
            return null;
        }

        var environments = await HttpClient.GetFromJsonAsync(
            "Environments",
            GeneratedJsonContext.Default.ListResponseEnvironmentListItem
        );
        return environments?.Items.FirstOrDefault(e => e.Uid == uid)?.Name;
    }

    private async ValueTask<GridItemsProviderResult<FolderItem>> GetDataAsync(
        GridItemsProviderRequest<FolderItem> gridRequest
    )
    {
        if (FolderUid is not { } folderUid)
        {
            return GridRequestExtensions.EmptyGridResult<FolderItem>();
        }

        try
        {
            var request = new FolderItemListRequest(folderUid)
            {
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
                Filter = _searchValue,
                EnvironmentUid = _environmentUid,
                ExpiringOnly = _expiringOnly,
            };
            var response = await HttpClient.GetFromJsonAsync(
                "Folders/Items",
                request,
                GeneratedJsonContext.Default.ListResponseFolderItem,
                gridRequest.CancellationToken
            );

            if (response?.Items != null)
            {
                return response.Items.ToGridResult(response.TotalCount);
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }

        return GridRequestExtensions.EmptyGridResult<FolderItem>();
    }

    private async Task RefreshAsync()
    {
        // the grid isn't rendered while no folder is selected, or one without access
        if (_grid != null && IsAccessible)
        {
            await _grid.RefreshDataAsync();
        }
    }

    private async Task UploadAsync()
    {
        await ShowEditDialogAsync("Upload File", null, SecretKind.File);
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await RefreshAsync();
    }

    private async Task ShowEditDialogAsync(string title, Guid? secretUid, SecretKind kind)
    {
        if (FolderUid == null)
        {
            return;
        }

        var folderUid = FolderUid.Value;
        await DialogService.ShowDrawerAsync<EditSecretDialog>(options =>
        {
            options.Header.Title = title;
            options.Alignment = DialogAlignment.End;
            options.Size = DialogSize.Medium;
            options.Parameters.Add(nameof(EditSecretDialog.SecretUid), secretUid);
            options.Parameters.Add(nameof(EditSecretDialog.FolderUid), folderUid);
            options.Parameters.Add(nameof(EditSecretDialog.Kind), kind);
        });
        await RefreshAsync();
    }

    private async Task ShowTransformDialogAsync(string title, Guid? transformUid)
    {
        if (FolderUid == null)
        {
            return;
        }

        var folderUid = FolderUid.Value;
        await DialogService.ShowDrawerAsync<EditTransformDialog>(options =>
        {
            options.Header.Title = title;
            options.Alignment = DialogAlignment.End;
            // the steps and the preview side by side: as wide as a large dialog (Fluent sizes only medium side panels;
            // the panel and its body take their width from this variable)
            options.Style = "--drawer-width: min(940px, calc(100vw - 48px));";
            options.Parameters.Add(nameof(EditTransformDialog.TransformUid), transformUid);
            options.Parameters.Add(nameof(EditTransformDialog.FolderUid), folderUid);
        });
        await RefreshAsync();
    }
}
