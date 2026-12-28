using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.UserGroups.Components;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;
using Credible.Shared.Models.UserGroups;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.UserGroups;

public partial class UserGroups
{
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private readonly List<RoleListItem> _roles = [];
    private readonly List<User> _users = [];
    private FluentDataGrid<UserGroup> _grid = null!;
    private bool _isLoading;
    private string? _appliedSearch;
    private string? _searchValue;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    [Inject]
    public IPermissionsService PermissionsService { get; set; } = null!;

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

    protected override async Task OnInitializedAsync()
    {
        var permissions = await PermissionsService.GetAsync();
        if (!permissions.CanWrite(PermissionArea.UserGroups))
        {
            return;
        }

        // the dialog offers the users and roles the user can see; the server checks which ones they may assign
        var loads = new List<Task> { LoadRolesAsync() };
        if (permissions.CanRead(PermissionArea.Users))
        {
            loads.Add(LoadUsersAsync());
        }

        await Task.WhenAll(loads);
    }

    private async Task LoadRolesAsync()
    {
        _roles.Clear();
        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Roles",
                GeneratedJsonContext.Default.ListResponseRoleListItem
            );
            if (response?.Items != null)
            {
                _roles.AddRange(response.Items.Where(r => !r.IsBuiltIn));
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (HttpRequestException ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync(UserGroupsTexts.Create, new UserGroup());
    }

    private async Task DeleteAsync(UserGroup group)
    {
        var confirmed = await DialogService.ConfirmAsync(
            UserGroupsTexts.Delete,
            string.Format(CultureInfo.CurrentCulture, UserGroupsTexts.DeleteQuestion, group.Name),
            CommonTexts.Delete
        );

        if (!confirmed)
        {
            return;
        }

        try
        {
            _isLoading = true;

            using var response = await HttpClient.DeleteAsync($"UserGroups/{group.Uid}");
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

    private async Task EditAsync(UserGroup group)
    {
        await ShowEditDialogAsync(UserGroupsTexts.Edit, group);
    }

    private async ValueTask<GridItemsProviderResult<UserGroup>> GetDataAsync(
        GridItemsProviderRequest<UserGroup> gridRequest
    )
    {
        try
        {
            var request = new UserGroupListRequest
            {
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
                Filter = _searchValue,
            };
            var response = await HttpClient.GetFromJsonAsync(
                "UserGroups",
                request,
                GeneratedJsonContext.Default.ListResponseUserGroupListItem,
                gridRequest.CancellationToken
            );
            if (response?.Items != null)
            {
                return response
                    .Items.Select(i => new UserGroup { Uid = i.Uid, Name = i.Name })
                    .ToGridResult(response.TotalCount);
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }

        return GridRequestExtensions.EmptyGridResult<UserGroup>();
    }

    private async Task LoadUsersAsync()
    {
        _users.Clear();

        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Users",
                GeneratedJsonContext.Default.ListResponseUserListItem
            );
            if (response?.Items != null)
            {
                _users.AddRange(response.Items.Select(i => new User(i.Uid, i.Email)));
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }

    private async Task ShowEditDialogAsync(string title, UserGroup userGroup)
    {
        if (userGroup.Uid != null)
        {
            var detailResponse = await HttpClient.GetFromJsonAsync(
                $"UserGroups/{userGroup.Uid}",
                GeneratedJsonContext.Default.UserGroupDetailResponse
            );
            if (detailResponse != null)
            {
                userGroup.Users = detailResponse.Users;
                userGroup.Roles = detailResponse.Roles;
            }
        }

        var result = await DialogService.ShowPanelAsync<EditUserGroupDialog>(title, options =>
        {
            options.Parameters.Add(nameof(EditUserGroupDialog.UserGroup), userGroup);
            options.Parameters.Add(nameof(EditUserGroupDialog.Users), _users);
            options.Parameters.Add(nameof(EditUserGroupDialog.Roles), _roles);
        });

        if (!result.Cancelled)
        {
            await _grid.RefreshDataAsync();
        }
    }
}
