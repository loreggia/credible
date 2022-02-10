using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.UserGroups.Components;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Pages.UserGroups;

public partial class UserGroups
{
    private readonly List<User> _users = new List<User>();
    private string? _searchValue;
    private MudTable<UserGroup> _table = null!;

    [Inject]
    public IDialogService DialogService { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await LoadUsersAsync();
    }

    private async Task CreateAsync()
    {
        await ShowEditDialogAsync("Create User Group", new UserGroup());
    }

    private async Task DeleteAsync(UserGroup group)
    {
        var confirmation = await DialogService.ShowMessageBox("Confirmation",
            $"Are you sure you want to delete the user group '{group.Name}'?", cancelText: "Cancel");

        if (confirmation != true)
        {
            return;
        }

        var response = await HttpClient.DeleteAsync($"UserGroups/{group.Uid}");
        Snackbar.HandleResponse(response);
        await _table.ReloadServerData();
    }

    private async Task EditAsync(UserGroup group)
    {
        await ShowEditDialogAsync("Edit User Group", group);
    }

    private async Task<TableData<UserGroup>> GetDataAsync(TableState tableState)
    {
        var result = new TableData<UserGroup>();

        try
        {
            var request = new ListRequest<UserGroupListItem>(tableState.Page, tableState.PageSize, _searchValue);
            var response = await HttpClient.GetFromJsonAsync<ListResponse<UserGroupListItem>>("UserGroups", request);
            if (response?.Items != null)
            {
                result.Items = response
                    .Items
                    .Select(i => new UserGroup { Uid = i.Uid, Name = i.Name })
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

    private async Task LoadUsersAsync()
    {
        _users.Clear();

        try
        {
            var response = await HttpClient.GetFromJsonAsync<ListResponse<Shared.Models.Users.UserListItem>>("Users");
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

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }

    private async Task ShowEditDialogAsync(string title, UserGroup userGroup)
    {
        if (userGroup.Uid != null)
        {
            var detailResponse = await HttpClient.GetFromJsonAsync<UserGroupDetailResponse>($"UserGroups/{userGroup.Uid}");
            if (detailResponse != null)
            {
                userGroup.Users = detailResponse.Users;
            }
        }

        var parameters = new DialogParameters
        {
            {nameof(EditUserGroupDialog.UserGroup), userGroup},
            {nameof(EditUserGroupDialog.Users), _users}
        };
        var dialog = DialogService.Show<EditUserGroupDialog>(title, parameters);
        var result = await dialog.Result;

        if (result.Cancelled)
        {
            return;
        }

        HttpResponseMessage response;
        if (userGroup.Uid == null)
        {
            var createRequest = new CreateUserGroupRequest(userGroup.Name!, userGroup.Users);
            response = await HttpClient.PostAsJsonAsync("UserGroups", createRequest);
        }
        else
        {
            var updateRequest = new UpdateUserGroupRequest(userGroup.Uid.Value, userGroup.Name!, userGroup.Users);
            response = await HttpClient.PutAsJsonAsync($"UserGroups/{userGroup.Uid}", updateRequest);
        }

        Snackbar.HandleResponse(response);
        await _table.ReloadServerData();
    }
}
