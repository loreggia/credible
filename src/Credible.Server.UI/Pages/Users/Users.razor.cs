using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Users.Components;
using Credible.Server.UI.Pages.Users.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.Users;

public partial class Users
{
    private readonly List<UserGroup> _userGroups = new List<UserGroup>();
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
        var confirmation = await DialogService.ShowMessageBox("Confirmation",
            $"Are you sure you want to delete the user '{user.Email}'?", cancelText: "Cancel");

        if (confirmation != true)
        {
            return;
        }

        var response = await HttpClient.DeleteAsync($"Users/{user.Uid}");
        Snackbar.HandleResponse(response);
        await _table.ReloadServerData();
    }

    private async Task EditAsync(User user)
    {
        await ShowEditDialogAsync("Edit User", user);
    }

    private async Task<TableData<User>> GetDataAsync(TableState tableState)
    {
        var result = new TableData<User>();

        try
        {
            var request = new ListRequest<UserListItem>(tableState.Page, tableState.PageSize, _searchValue);
            var response = await HttpClient.GetFromJsonAsync<ListResponse<UserListItem>>("Users", request);
            if (response?.Items != null)
            {
                result.Items = response
                    .Items
                    .Select(i => new User { Uid = i.Uid, Email = i.Email })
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
            var response = await HttpClient.GetFromJsonAsync<ListResponse<Shared.Models.UserGroups.UserGroupListItem>>("UserGroups");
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
            var detailResponse = await HttpClient.GetFromJsonAsync<UserDetailResponse>($"Users/{user.Uid}");
            if (detailResponse != null)
            {
                user.UserGroups = detailResponse.Groups;
            }
        }

        var parameters = new DialogParameters
        {
            {nameof(EditUserDialog.User), user},
            {nameof(EditUserDialog.UserGroups), _userGroups}
        };
        var dialog = DialogService.Show<EditUserDialog>(title, parameters);
        var result = await dialog.Result;

        if (result.Cancelled)
        {
            return;
        }

        HttpResponseMessage response;
        if (user.Uid == null)
        {
            var createRequest = new CreateUserRequest(user.Email!, user.UserGroups);
            response = await HttpClient.PostAsJsonAsync("Users", createRequest);
        }
        else
        {
            var updateRequest = new UpdateUserRequest(user.Uid.Value, user.Email!, user.UserGroups);
            response = await HttpClient.PutAsJsonAsync($"Users/{user.Uid}", updateRequest);
        }

        Snackbar.HandleResponse(response);
        await _table.ReloadServerData();
    }
}
