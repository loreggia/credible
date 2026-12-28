using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Users.Components;
using Credible.Server.UI.Pages.Users.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Users;

public partial class Users
{
    private readonly List<RoleListItem> _roles = [];
    private readonly List<UserGroup> _userGroups = [];
    private readonly PaginationState _pagination = new() { ItemsPerPage = GridRequestExtensions.DefaultPageSize };
    private FluentDataGrid<User> _grid = null!;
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

    private UserPermissions _permissions = UserPermissions.None;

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
        _permissions = await PermissionsService.GetAsync();
        if (!_permissions.CanWrite(PermissionArea.Users))
        {
            return;
        }

        // the dialog offers the groups and roles the user can see; the server checks which ones they may assign
        var loads = new List<Task> { LoadRolesAsync() };
        if (_permissions.CanRead(PermissionArea.UserGroups))
        {
            loads.Add(LoadUserGroupsAsync());
        }

        await Task.WhenAll(loads);
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync(UsersTexts.Create, new User());
    }

    private async Task DeleteAsync(User user)
    {
        var confirmed = await DialogService.ConfirmAsync(
            UsersTexts.Delete,
            string.Format(CultureInfo.CurrentCulture, UsersTexts.DeleteQuestion, user.Email),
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

            using var response = await HttpClient.DeleteAsync($"Users/{user.Uid}");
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

    private async Task EditAsync(User user)
    {
        await ShowEditDialogAsync(UsersTexts.Edit, user);
    }

    private async ValueTask<GridItemsProviderResult<User>> GetDataAsync(GridItemsProviderRequest<User> gridRequest)
    {
        try
        {
            var request = new UserListRequest
            {
                PageIndex = gridRequest.GetPageIndex(),
                PageSize = gridRequest.GetPageSize(),
                Filter = _searchValue,
            };
            var response = await HttpClient.GetFromJsonAsync(
                "Users",
                request,
                GeneratedJsonContext.Default.ListResponseUserListItem,
                gridRequest.CancellationToken
            );
            if (response?.Items != null)
            {
                return response
                    .Items.Select(i => new User
                    {
                        Uid = i.Uid,
                        Email = i.Email,
                        IsAdmin = i.IsAdmin,
                    })
                    .ToGridResult(response.TotalCount);
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }

        return GridRequestExtensions.EmptyGridResult<User>();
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
                // the administrator role is set with its own switch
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

    private async Task LoadUserGroupsAsync()
    {
        _userGroups.Clear();
        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "UserGroups",
                GeneratedJsonContext.Default.ListResponseUserGroupListItem
            );
            if (response?.Items != null)
            {
                _userGroups.AddRange(response.Items.Select(i => new UserGroup(i.Uid, i.Name)));
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
    }

    private async Task ResetPasswordAsync(User user)
    {
        var confirmed = await DialogService.ConfirmAsync(
            UsersTexts.ResetPassword,
            string.Format(CultureInfo.CurrentCulture, UsersTexts.ResetPasswordQuestion, user.Email),
            UsersTexts.Send
        );

        if (!confirmed)
        {
            return;
        }

        try
        {
            _isLoading = true;
            StateHasChanged();

            var response = await SendResetPasswordAsync(user, generatePassword: false);
            if (response == null)
            {
                return;
            }

            if (response.SetPasswordMailSent)
            {
                await Notifications.ShowSuccessAsync(
                    string.Format(CultureInfo.CurrentCulture, UsersTexts.MailSent, user.Email)
                );
                return;
            }

            _isLoading = false;
            StateHasChanged();

            var generate = await DialogService.ConfirmAsync(
                UsersTexts.ResetPassword,
                UsersTexts.GeneratePasswordQuestion,
                UsersTexts.Generate
            );

            if (!generate)
            {
                return;
            }

            _isLoading = true;
            StateHasChanged();

            response = await SendResetPasswordAsync(user, generatePassword: true);
            if (response?.Password == null)
            {
                return;
            }

            var password = response.Password;
            await DialogService.ShowDialogAsync<PasswordDialog>(options =>
            {
                options.SetTitle(UsersTexts.NewPassword);
                options.Parameters.Add(nameof(PasswordDialog.User), user);
                options.Parameters.Add(nameof(PasswordDialog.Password), password);
            });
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

    private async Task<ResetUserPasswordResponse?> SendResetPasswordAsync(User user, bool generatePassword)
    {
        using var response = await HttpClient.PutAsync(
            $"Users/{user.Uid}/ResetPassword?generatePassword={(generatePassword ? "true" : "false")}",
            null
        );

        if (!response.IsSuccessStatusCode)
        {
            await Notifications.HandleResponseAsync(response);
            return null;
        }

        return await response.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.ResetUserPasswordResponse);
    }

    private async Task SearchValueChangedAsync(string? value)
    {
        _searchValue = value;
        await _pagination.SetCurrentPageIndexAsync(0);
        await _grid.RefreshDataAsync();
    }

    private async Task ShowEditDialogAsync(string title, User user)
    {
        if (user.Uid != null)
        {
            var detailResponse = await HttpClient.GetFromJsonAsync(
                $"Users/{user.Uid}",
                GeneratedJsonContext.Default.UserDetailResponse
            );
            if (detailResponse != null)
            {
                user.UserGroups = detailResponse.Groups;
                user.Roles = detailResponse.Roles;
            }
        }

        var result = await DialogService.ShowPanelAsync<EditUserDialog>(title, options =>
        {
            options.Parameters.Add(nameof(EditUserDialog.User), user);
            options.Parameters.Add(nameof(EditUserDialog.UserGroups), _userGroups);
            options.Parameters.Add(nameof(EditUserDialog.Roles), _roles);
            options.Parameters.Add(nameof(EditUserDialog.CanChangeAdmin), _permissions.IsAdmin);
        });

        if (!result.Cancelled)
        {
            await _grid.RefreshDataAsync();
        }
    }
}
