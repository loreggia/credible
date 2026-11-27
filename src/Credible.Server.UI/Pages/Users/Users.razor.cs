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
        var confirmation = await DialogService.ShowMessageBoxAsync(
            "Reset password",
            $"Send '{user.Email}' a mail with a link to set a new password?",
            yesText: "Send",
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

            var response = await SendResetPasswordAsync(user, generatePassword: false);
            if (response == null)
            {
                return;
            }

            if (response.SetPasswordMailSent)
            {
                Snackbar.Add($"The mail was sent to '{user.Email}'.", Severity.Success);
                return;
            }

            _isLoading = false;
            StateHasChanged();

            var generate = await DialogService.ShowMessageBoxAsync(
                "Reset password",
                "The mail couldn't be sent, e.g. because email isn't configured. Generate a new password instead and "
                    + "pass it on to the user?",
                yesText: "Generate",
                cancelText: "Cancel"
            );

            if (generate != true)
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

            var parameters = new DialogParameters
            {
                { nameof(PasswordDialog.User), user },
                { nameof(PasswordDialog.Password), response.Password },
            };
            await DialogService.ShowAsync<PasswordDialog>("New password", parameters);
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

    private async Task<ResetUserPasswordResponse?> SendResetPasswordAsync(User user, bool generatePassword)
    {
        using var response = await HttpClient.PutAsync(
            $"Users/{user.Uid}/ResetPassword?generatePassword={(generatePassword ? "true" : "false")}",
            null
        );

        if (!response.IsSuccessStatusCode)
        {
            Snackbar.HandleResponse(response);
            return null;
        }

        return await response.Content.ReadFromJsonAsync(GeneratedJsonContext.Default.ResetUserPasswordResponse);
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
                GeneratedJsonContext.Default.UserDetailResponse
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
