using System.Net;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Environments.Components;
using Credible.Server.UI.Pages.Environments.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Environments;

/// <summary>
/// Lists the environments. Everyone can see them; changing them needs Write on the Environments area.
/// </summary>
public partial class Environments
{
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private bool _canWrite;

    // the ends of the whole list, if the page shows them: they can't move further
    private Guid? _firstUid;
    private Guid? _lastUid;

    private FluentDataGrid<EnvironmentListItem> _grid = null!;
    private bool _isLoading;
    private string? _searchValue;

    private bool IsSearching => !string.IsNullOrEmpty(_searchValue);

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    [Inject]
    public IPermissionsService PermissionsService { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        var permissions = await PermissionsService.GetAsync();
        _canWrite = permissions.CanWrite(PermissionArea.Environments);
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync(new EnvironmentModel(), EnvironmentsTexts.Create);
    }

    private async Task DeleteAsync(EnvironmentListItem environment)
    {
        var confirmed = await DialogService.ConfirmAsync(
            EnvironmentsTexts.Delete,
            string.Format(CultureInfo.CurrentCulture, EnvironmentsTexts.DeleteQuestion, environment.Name),
            CommonTexts.Delete
        );

        if (!confirmed)
        {
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            var response = await HttpClient.DeleteAsync($"Environments/{environment.Uid}");

            // the environment has overridden secret values: deleting it deletes them too
            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                response.Dispose();
                _isLoading = false;

                var deleteOverrides = await DialogService.ConfirmAsync(
                    EnvironmentsTexts.DeleteOverrides,
                    string.Format(
                        CultureInfo.CurrentCulture,
                        EnvironmentsTexts.DeleteOverridesQuestion,
                        environment.Name
                    ),
                    CommonTexts.Delete
                );
                if (!deleteOverrides)
                {
                    return;
                }

                _isLoading = true;
                StateHasChanged();
                response = await HttpClient.DeleteAsync($"Environments/{environment.Uid}?force=true");
            }

            using (response)
            {
                await Notifications.HandleResponseAsync(response);
            }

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

    private async Task EditAsync(EnvironmentListItem environment)
    {
        await ShowEditDialogAsync(EnvironmentModel.From(environment), EnvironmentsTexts.Edit);
    }

    private async ValueTask<GridItemsProviderResult<EnvironmentListItem>> GetDataAsync(
        GridItemsProviderRequest<EnvironmentListItem> gridRequest
    )
    {
        try
        {
            var request = new EnvironmentListRequest
            {
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
                Filter = _searchValue,
            };
            var response = await HttpClient.GetFromJsonAsync(
                "Environments",
                request,
                GeneratedJsonContext.Default.ListResponseEnvironmentListItem,
                gridRequest.CancellationToken
            );

            if (response?.Items != null)
            {
                _firstUid = request.PageIndex == 0 ? response.Items.FirstOrDefault()?.Uid : null;
                _lastUid =
                    request.PageIndex * request.PageSize + response.Items.Count >= response.TotalCount
                        ? response.Items.LastOrDefault()?.Uid
                        : null;
                return response.Items.ToGridResult(response.TotalCount);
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

        return GridRequestExtensions.EmptyGridResult<EnvironmentListItem>();
    }

    /// <summary>
    /// Moves an environment by <paramref name="offset"/> places. The list shows the result, so only an error is reported.
    /// </summary>
    private async Task MoveAsync(EnvironmentListItem environment, int offset)
    {
        try
        {
            using var response = await HttpClient.PostAsJsonAsync(
                $"Environments/{environment.Uid}/Move",
                new MoveEnvironmentRequest(environment.Uid, offset),
                GeneratedJsonContext.Default.MoveEnvironmentRequest
            );
            if (!response.IsSuccessStatusCode)
            {
                await Notifications.HandleResponseAsync(response);
            }

            await _grid.RefreshDataAsync();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }

    private async Task ShowEditDialogAsync(EnvironmentModel environment, string title)
    {
        var result = await DialogService.ShowPanelAsync<EditEnvironmentDialog>(title, options =>
        {
            options.Parameters.Add(nameof(EditEnvironmentDialog.Environment), environment);
        });

        if (!result.Cancelled)
        {
            await _grid.RefreshDataAsync();
        }
    }
}
