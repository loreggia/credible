using System.ComponentModel.DataAnnotations;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;

namespace Credible.Server.UI.Pages.UserGroups.Components;

public partial class EditUserGroupDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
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

    private IEnumerable<User> SelectedUsers => Users.Where(u => UserGroup.Users?.Contains(u.Uid) == true);

    private Task CancelAsync() => Dialog.CancelAsync();

    private void OnSelectedUsersChanged(IEnumerable<User> users)
    {
        UserGroup.Users = users.Select(u => u.Uid).ToList();
    }

    private async Task Submit()
    {
        try
        {
            _isLoading = true;

            HttpResponseMessage response;
            if (UserGroup.Uid == null)
            {
                var createRequest = new CreateUserGroupRequest(UserGroup.Name!, UserGroup.Users);
                response = await HttpClient.PostAsJsonAsync(
                    "UserGroups",
                    createRequest,
                    GeneratedJsonContext.Default.CreateUserGroupRequest
                );
            }
            else
            {
                var updateRequest = new UpdateUserGroupRequest(UserGroup.Uid.Value, UserGroup.Name!, UserGroup.Users);
                response = await HttpClient.PutAsJsonAsync(
                    $"UserGroups/{UserGroup.Uid}",
                    updateRequest,
                    GeneratedJsonContext.Default.UpdateUserGroupRequest
                );
            }

            await Notifications.HandleResponseAsync(response);

            if (response.IsSuccessStatusCode)
            {
                await Dialog.CloseAsync();
            }

            response.Dispose();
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
}
