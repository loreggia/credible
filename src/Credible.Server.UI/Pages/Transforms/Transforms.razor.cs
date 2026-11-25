using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Transforms.Components;
using Credible.Server.UI.Pages.Transforms.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Transforms;

public partial class Transforms
{
    private bool _isLoading;
    private string? _searchValue;
    private MudTable<Transform> _table = null!;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync(null, "Create Transform");
    }

    private async Task DeleteAsync(Transform transform)
    {
        var confirmation = await DialogService.ShowMessageBoxAsync(
            "Confirmation",
            $"Are you sure you want to delete the transform '{transform.Name}'?",
            cancelText: "Cancel"
        );

        if (confirmation != true)
        {
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            using var response = await HttpClient.DeleteAsync($"Transforms/{transform.Uid}");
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

    private async Task EditAsync(Transform transform)
    {
        await ShowEditDialogAsync(transform.Uid, "Edit Transform");
    }

    private async Task<TableData<Transform>> GetDataAsync(TableState state, CancellationToken ct)
    {
        var result = new TableData<Transform>();

        try
        {
            var request = new TransformListRequest
            {
                Filter = _searchValue,
                PageIndex = state.Page,
                PageSize = state.PageSize,
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<TransformListItem>>(
                "Transforms",
                request,
                ct
            );

            if (response?.Items != null)
            {
                result.TotalItems = (int)response.TotalCount;
                result.Items = response.Items.Select(item => new Transform(item.Uid, item.Name));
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

        return result;
    }

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }

    private async Task ShowEditDialogAsync(Guid? uid, string title)
    {
        var parameters = new DialogParameters { { nameof(EditTransformDialog.TransformUid), uid } };
        var dialog = await DialogService.ShowAsync<EditTransformDialog>(
            title,
            parameters,
            new DialogOptions() { FullWidth = true, MaxWidth = MaxWidth.Large }
        );
        await dialog.Result;
        await _table.ReloadServerData();
    }
}
