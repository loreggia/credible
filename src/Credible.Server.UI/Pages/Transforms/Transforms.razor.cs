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
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private FluentDataGrid<Transform> _grid = null!;
    private bool _isLoading;
    private string? _searchValue;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync(null, "Create Transform");
    }

    private async Task DeleteAsync(Transform transform)
    {
        var confirmed = await DialogService.ConfirmAsync(
            "Delete Transform",
            $"Are you sure you want to delete the transform '{transform.Name}'?",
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

            using var response = await HttpClient.DeleteAsync($"Transforms/{transform.Uid}");
            await Notifications.HandleResponseAsync(response);

            await _grid.RefreshDataAsync();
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

    private async Task EditAsync(Transform transform)
    {
        await ShowEditDialogAsync(transform.Uid, "Edit Transform");
    }

    private async Task ViewAsync(Transform transform)
    {
        await ShowEditDialogAsync(transform.Uid, "View Transform", readOnly: true);
    }

    private async ValueTask<GridItemsProviderResult<Transform>> GetDataAsync(
        GridItemsProviderRequest<Transform> gridRequest
    )
    {
        try
        {
            var request = new TransformListRequest
            {
                Filter = _searchValue,
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<TransformListItem>>(
                "Transforms",
                request,
                gridRequest.CancellationToken
            );

            if (response?.Items != null)
            {
                return response
                    .Items.Select(item => new Transform(item.Uid, item.Name))
                    .ToGridResult(response.TotalCount);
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

        return GridRequestExtensions.EmptyGridResult<Transform>();
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }

    private async Task ShowEditDialogAsync(Guid? uid, string title, bool readOnly = false)
    {
        await DialogService.ShowDialogAsync<EditTransformDialog>(options =>
        {
            options.Header.Title = title;
            options.Size = DialogSize.Large;
            options.Parameters.Add(nameof(EditTransformDialog.TransformUid), uid);
            options.Parameters.Add(nameof(EditTransformDialog.ReadOnly), readOnly);
        });
        await _grid.RefreshDataAsync();
    }
}
