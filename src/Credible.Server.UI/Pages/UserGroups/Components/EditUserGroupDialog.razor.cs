using System.ComponentModel.DataAnnotations;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Roles;
using Credible.Shared.Models.UserGroups;

namespace Credible.Server.UI.Pages.UserGroups.Components;

public partial class EditUserGroupDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private ErrorResponse? _error;
    private bool _isLoading;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    [Parameter, Required]
    public UserGroup UserGroup { get; set; } = null!;

    [Parameter, Required]
    public IEnumerable<User> Users { get; set; } = null!;

    /// <summary>
    /// The roles to choose from, without the administrator role.
    /// </summary>
    [Parameter]
    public IEnumerable<RoleListItem> Roles { get; set; } = [];

    private IEnumerable<RoleListItem> SelectedRoles => Roles.Where(r => UserGroup.Roles?.Contains(r.Uid) == true);

    private IEnumerable<User> SelectedUsers => Users.Where(u => UserGroup.Users?.Contains(u.Uid) == true);

    private Task CancelAsync() => Dialog.CancelAsync();

    private void OnSelectedRolesChanged(IEnumerable<RoleListItem> roles)
    {
        UserGroup.Roles = roles.Select(r => r.Uid).ToList();
    }

    private void OnSelectedUsersChanged(IEnumerable<User> users)
    {
        UserGroup.Users = users.Select(u => u.Uid).ToList();
    }

    private async Task Submit()
    {
        _error = null;

        try
        {
            _isLoading = true;

            HttpResponseMessage response;
            if (UserGroup.Uid == null)
            {
                var createRequest = new CreateUserGroupRequest(UserGroup.Name!, UserGroup.Users, UserGroup.Roles);
                response = await HttpClient.PostAsJsonAsync(
                    "UserGroups",
                    createRequest,
                    GeneratedJsonContext.Default.CreateUserGroupRequest
                );
            }
            else
            {
                var updateRequest = new UpdateUserGroupRequest(
                    UserGroup.Uid.Value,
                    UserGroup.Name!,
                    UserGroup.Users,
                    UserGroup.Roles
                );
                response = await HttpClient.PutAsJsonAsync(
                    $"UserGroups/{UserGroup.Uid}",
                    updateRequest,
                    GeneratedJsonContext.Default.UpdateUserGroupRequest
                );
            }

            _error = await response.GetErrorResponseAsync();

            if (_error is null)
            {
                await Notifications.ShowSuccessAsync(CommonTexts.ChangesSaved);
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
