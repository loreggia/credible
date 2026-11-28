using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class SecretsList : IAsyncDisposable
{
    private IJSObjectReference? _fileDownloadModule;
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private Guid? _environmentUid;
    private FluentDataGrid<Secret>? _grid;
    private bool _isLoading;
    private Guid? _prevFolderId;
    private string? _searchValue;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Parameter]
    public Guid? FolderUid { get; set; }

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public IJSRuntime JsRuntime { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    protected override async Task OnParametersSetAsync()
    {
        if (FolderUid != _prevFolderId)
        {
            _prevFolderId = FolderUid;
            await _pagination.SetCurrentPageIndexAsync(0);
            await RefreshAsync();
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
    /// Downloads the file of a file secret in the list's environment, with a one-time token.
    /// </summary>
    private async Task DownloadAsync(Secret secret)
    {
        try
        {
            _isLoading = true;
            StateHasChanged();

            // the module is only needed by lists with file secrets, so it's imported on the first download
            _fileDownloadModule ??= await JsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/FileDownload.js");

            var environment = await GetEnvironmentNameAsync();
            var ott = await HttpClient.GetOneTimeTokenAsync();
            var baseAddress = HttpClient.BaseAddress?.ToString().TrimEnd('/');
            await _fileDownloadModule.InvokeVoidAsync(
                "triggerFileDownload",
                SecretFileUrls.Get(baseAddress, secret.Uid!.Value, environment, ott),
                secret.ListFile?.FileName ?? secret.Name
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

    private async Task DeleteAsync(Secret secret)
    {
        var confirmed = await DialogService.ConfirmAsync(
            "Delete Secret",
            $"Are you sure you want to delete the secret '{secret.Name}'?",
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

            using var response = await HttpClient.DeleteAsync($"Secrets/{secret.Uid}");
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

    private async Task EditAsync(Secret secret)
    {
        await ShowEditDialogAsync(
            secret.Kind == SecretKind.File ? "Edit File" : "Edit Secret",
            secret.Uid,
            secret.Kind
        );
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

    private async ValueTask<GridItemsProviderResult<Secret>> GetDataAsync(GridItemsProviderRequest<Secret> gridRequest)
    {
        if (FolderUid is not { } folderUid)
        {
            return GridRequestExtensions.EmptyGridResult<Secret>();
        }

        try
        {
            var request = new SecretListRequest(folderUid)
            {
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
                Filter = _searchValue,
                EnvironmentUid = _environmentUid,
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<SecretListItem>>(
                "Secrets",
                request,
                gridRequest.CancellationToken
            );

            if (response?.Items != null)
            {
                return response
                    .Items.Select(i => new Secret(folderUid)
                    {
                        Uid = i.Uid,
                        Name = i.Name,
                        ValueSource = i.ValueSource,
                        Kind = i.Kind,
                        ListFile = i.File,
                    })
                    .ToGridResult(response.TotalCount);
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }

        return GridRequestExtensions.EmptyGridResult<Secret>();
    }

    private async Task RefreshAsync()
    {
        // the grid isn't rendered while no folder is selected
        if (_grid != null)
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
}
