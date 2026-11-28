using System.ComponentModel.DataAnnotations;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Users.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Roles;
using Credible.Shared.Models.Users;

namespace Credible.Server.UI.Pages.Users.Components;

public partial class EditUserDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private ErrorResponse? _error;
    private bool _isLoading;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    [Parameter, Required]
    public User User { get; set; } = null!;

    [Parameter, Required]
    public IEnumerable<UserGroup> UserGroups { get; set; } = null!;

    /// <summary>
    /// The roles to choose from, without the administrator role.
    /// </summary>
    [Parameter]
    public IEnumerable<RoleListItem> Roles { get; set; } = [];

    /// <summary>
    /// Whether the administrator switch is shown: only administrators can change it.
    /// </summary>
    [Parameter]
    public bool CanChangeAdmin { get; set; }

    private IEnumerable<RoleListItem> SelectedRoles => Roles.Where(r => User.Roles?.Contains(r.Uid) == true);

    private IEnumerable<UserGroup> SelectedUserGroups =>
        UserGroups.Where(g => User.UserGroups?.Contains(g.Uid) == true);

    private Task CancelAsync() => Dialog.CancelAsync();

    private void OnSelectedRolesChanged(IEnumerable<RoleListItem> roles)
    {
        User.Roles = roles.Select(r => r.Uid).ToList();
    }

    private void OnSelectedUserGroupsChanged(IEnumerable<UserGroup> userGroups)
    {
        User.UserGroups = userGroups.Select(g => g.Uid).ToList();
    }

    private async Task Submit()
    {
        _error = null;

        _isLoading = true;

        try
        {
            HttpResponseMessage response;
            if (User.Uid == null)
            {
                var createRequest = new CreateUserRequest(User.Email!, User.IsAdmin, User.UserGroups, User.Roles);
                response = await HttpClient.PostAsJsonAsync(
                    "Users",
                    createRequest,
                    GeneratedJsonContext.Default.CreateUserRequest
                );
            }
            else
            {
                var updateRequest = new UpdateUserRequest(
                    User.Uid.Value,
                    User.Email!,
                    User.IsAdmin,
                    User.UserGroups,
                    User.Roles
                );
                response = await HttpClient.PutAsJsonAsync(
                    $"Users/{User.Uid}",
                    updateRequest,
                    GeneratedJsonContext.Default.UpdateUserRequest
                );
            }

            _error = await response.GetErrorResponseAsync();

            if (_error is null)
            {
                await Notifications.ShowSuccessAsync("Changes saved.");
                if (User.Uid == null)
                {
                    var created = await response.Content.ReadFromJsonAsync(
                        GeneratedJsonContext.Default.CreateUserResponse
                    );
                    if (created is { SetPasswordMailSent: false })
                    {
                        await Notifications.ShowWarningAsync(
                            "The mail to set a password couldn't be sent. Use \"Reset password\" to give the user a password."
                        );
                    }
                }

                await Dialog.CloseAsync();
            }

            response.Dispose();
        }
        catch (Exception ex)
        {
            _error = ex.ToErrorResponse();
        }
        finally
        {
            _isLoading = false;
        }
    }
}
