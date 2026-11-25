using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Users.Components;
using Credible.Server.UI.Pages.Users.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.Users;

public partial class Users
{
    private readonly List<UserGroup> _userGroups = [];
    private bool _isLoading;
    private string? _searchValue;
    private MudTable<User> _table = null!;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await LoadUserGroupsAsync();
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync("Create User", new User());
    }

    private async Task DeleteAsync(User user)
    {
        var confirmation = await DialogService.ShowMessageBoxAsync(
            "Confirmation",
            $"Are you sure you want to delete the user '{user.Email}'?",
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

            using var response = await HttpClient.DeleteAsync($"Users/{user.Uid}");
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

    private async Task EditAsync(User user)
    {
        await ShowEditDialogAsync("Edit User", user);
    }

    private async Task<TableData<User>> GetDataAsync(TableState tableState, CancellationToken ct)
    {
        var result = new TableData<User>();

        try
        {
            var request = new UserListRequest
            {
                PageIndex = tableState.Page,
                PageSize = tableState.PageSize,
                Filter = _searchValue,
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<UserListItem>>("Users", request, ct);
            if (response?.Items != null)
            {
                result.Items = response
                    .Items.Select(i => new User
                    {
                        Uid = i.Uid,
                        Email = i.Email,
                        IsAdmin = i.IsAdmin,
                    })
                    .ToList();
                result.TotalItems = (int)response.TotalCount;
            }
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }

        return result;
    }

    private async Task LoadUserGroupsAsync()
    {
        _userGroups.Clear();
        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "UserGroups",
                GeneratedJsonContext.Web.ListResponseUserGroupListItem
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

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }

    private async Task ShowEditDialogAsync(string title, User user)
    {
        if (user.Uid != null)
        {
            var detailResponse = await HttpClient.GetFromJsonAsync(
                $"Users/{user.Uid}",
                GeneratedJsonContext.Web.UserDetailResponse
            );
            if (detailResponse != null)
            {
                user.UserGroups = detailResponse.Groups;
            }
        }

        var parameters = new DialogParameters
        {
            { nameof(EditUserDialog.User), user },
            { nameof(EditUserDialog.UserGroups), _userGroups },
        };
        var dialog = await DialogService.ShowAsync<EditUserDialog>(title, parameters);
        var result = await dialog.Result;

        if (result is not { Canceled: true })
        {
            await _table.ReloadServerData();
        }
    }
}
