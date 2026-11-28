using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class SecretsList
{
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

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync("Create Secret", null);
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
        await ShowEditDialogAsync("Edit Secret", secret.Uid);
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

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await RefreshAsync();
    }

    private async Task ShowEditDialogAsync(string title, Guid? secretUid)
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
        });
        await RefreshAsync();
    }
}
