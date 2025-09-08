using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class SecretsList
{
    private bool _isLoading;
    private Guid? _prevFolderId;
    private string? _searchValue;
    private MudTable<Secret> _table = null!;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Parameter]
    public Guid? FolderUid { get; set; }

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    protected override async Task OnParametersSetAsync()
    {
        if (FolderUid != _prevFolderId)
        {
            await _table.ReloadServerData();
            _prevFolderId = FolderUid;
        }

        await base.OnParametersSetAsync();
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync("Create secret", null);
    }

    private async Task DeleteAsync(Secret secret)
    {
        var confirmation = await DialogService.ShowMessageBox("Confirmation",
            $"Are you sure you want to delete the secret '{secret.Name}'?", cancelText: "Cancel");

        if (confirmation != true)
        {
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            using var response = await HttpClient.DeleteAsync($"Secrets/{secret.Uid}");
            Snackbar.HandleResponse(response);

            await _table.ReloadServerData();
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

    private async Task EditAsync(Secret secret)
    {
        await ShowEditDialogAsync("Edit secret", secret.Uid);
    }

    private async Task<TableData<Secret>> GetDataAsync(TableState tableState, CancellationToken ct)
    {
        var result = new TableData<Secret>
        {
            Items = Enumerable.Empty<Secret>()
        };

        if (FolderUid == null)
        {
            return result;
        }

        try
        {
            var request = new SecretListRequest(FolderUid.Value)
            {
                PageIndex = tableState.Page,
                PageSize = tableState.PageSize,
                Filter = _searchValue
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<SecretListItem>>("Secrets", request, ct);

            if (response?.Items != null)
            {
                result.Items = response.Items.Select(i => new Secret(FolderUid.Value) { Uid = i.Uid, Name = i.Name });
                result.TotalItems = (int)response.TotalCount;
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }

        return result;
    }

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }

    private async Task ShowEditDialogAsync(string title, Guid? secretUid)
    {
        if (FolderUid == null)
        {
            return;
        }

        var parameters = new DialogParameters
        {
            { nameof(EditSecretDialog.SecretUid), secretUid },
            { nameof(EditSecretDialog.FolderUid), FolderUid.Value }
        };
        var dialog = await DialogService.ShowAsync<EditSecretDialog>(title, parameters);
        await dialog.Result;
        await _table.ReloadServerData();
    }
}
