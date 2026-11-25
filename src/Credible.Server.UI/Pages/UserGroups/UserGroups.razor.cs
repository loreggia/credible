using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.UserGroups.Components;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Pages.UserGroups;

public partial class UserGroups
{
    private readonly List<User> _users = [];
    private bool _isLoading;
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
        var confirmation = await DialogService.ShowMessageBoxAsync(
            "Confirmation",
            $"Are you sure you want to delete the user group '{group.Name}'?",
            cancelText: "Cancel"
        );

        if (confirmation != true)
        {
            return;
        }

        try
        {
            _isLoading = true;

            using var response = await HttpClient.DeleteAsync($"UserGroups/{group.Uid}");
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

    private async Task EditAsync(UserGroup group)
    {
        await ShowEditDialogAsync("Edit User Group", group);
    }

    private async Task<TableData<UserGroup>> GetDataAsync(TableState tableState, CancellationToken ct)
    {
        var result = new TableData<UserGroup>();

        try
        {
            var request = new UserGroupListRequest
            {
                PageIndex = tableState.Page,
                PageSize = tableState.PageSize,
                Filter = _searchValue,
            };
            var response = await HttpClient.GetFromJsonAsync<ListResponse<UserGroupListItem>>(
                "UserGroups",
                request,
                ct
            );
            if (response?.Items != null)
            {
                result.Items = response.Items.Select(i => new UserGroup { Uid = i.Uid, Name = i.Name }).ToList();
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
            var response = await HttpClient.GetFromJsonAsync(
                "Users",
                GeneratedJsonContext.Web.ListResponseUserListItem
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

    private async Task SearchValueChangedAsync(string value)
    {
        _searchValue = value;
        await _table.ReloadServerData();
    }

    private async Task ShowEditDialogAsync(string title, UserGroup userGroup)
    {
        if (userGroup.Uid != null)
        {
            var detailResponse = await HttpClient.GetFromJsonAsync(
                $"UserGroups/{userGroup.Uid}",
                GeneratedJsonContext.Web.UserGroupDetailResponse
            );
            if (detailResponse != null)
            {
                userGroup.Users = detailResponse.Users;
            }
        }

        var parameters = new DialogParameters
        {
            { nameof(EditUserGroupDialog.UserGroup), userGroup },
            { nameof(EditUserGroupDialog.Users), _users },
        };
        var dialog = await DialogService.ShowAsync<EditUserGroupDialog>(title, parameters);
        var result = await dialog.Result;

        if (result is not { Canceled: true })
        {
            await _table.ReloadServerData();
        }
    }
}
