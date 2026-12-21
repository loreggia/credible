using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Roles.Components;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Roles;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Roles;

public partial class Roles
{
    /// <summary>
    /// Explains why the built-in Admin role has no actions.
    /// </summary>
    public const string BuiltInTooltip =
        "Built in to Credible: it always has full access and can't be edited or deleted.";

    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private FluentDataGrid<RoleListItem> _grid = null!;
    private bool _isLoading;
    private string? _appliedSearch;
    private string? _searchValue;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    /// <summary>
    /// The search to start with, e.g. from a search result.
    /// </summary>
    [SupplyParameterFromQuery(Name = "search")]
    public string? InitialSearch { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        // the query changes without a new page when a search result is opened from here
        if (InitialSearch == _appliedSearch)
        {
            return;
        }

        _appliedSearch = InitialSearch;
        _searchValue = InitialSearch;
        if (_grid != null)
        {
            await _pagination.SetCurrentPageIndexAsync(0);
            await _grid.RefreshDataAsync();
        }
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync(null, "Create role");
    }

    private async Task DeleteAsync(RoleListItem role)
    {
        var confirmed = await DialogService.ConfirmAsync(
            "Delete role",
            $"Are you sure you want to delete the role '{role.Name}'? Its users and groups lose what it grants.",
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

            using var response = await HttpClient.DeleteAsync($"Roles/{role.Uid}");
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

    private async Task EditAsync(RoleListItem role)
    {
        await ShowEditDialogAsync(role.Uid, "Edit role");
    }

    private async ValueTask<GridItemsProviderResult<RoleListItem>> GetDataAsync(
        GridItemsProviderRequest<RoleListItem> gridRequest
    )
    {
        try
        {
            var request = new RoleListRequest
            {
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
                Filter = _searchValue,
            };
            var response = await HttpClient.GetFromJsonAsync(
                "Roles",
                request,
                GeneratedJsonContext.Default.ListResponseRoleListItem,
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
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }

        return GridRequestExtensions.EmptyGridResult<RoleListItem>();
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }

    private async Task ShowEditDialogAsync(Guid? uid, string title)
    {
        var result = await DialogService.ShowDialogAsync<EditRoleDialog>(options =>
        {
            options.Header.Title = title;
            options.Parameters.Add(nameof(EditRoleDialog.RoleUid), uid);
        });

        if (!result.Cancelled)
        {
            await _grid.RefreshDataAsync();
        }
    }
}
