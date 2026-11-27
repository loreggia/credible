using System.ComponentModel.DataAnnotations;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Users.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;

namespace Credible.Server.UI.Pages.Users.Components;

public partial class EditUserDialog
{
    private bool _isLoading;
    private bool _isValid;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IMudDialogInstance MudDialog { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    [Parameter, Required]
    public User User { get; set; } = null!;

    [Parameter, Required]
    public IEnumerable<UserGroup> UserGroups { get; set; } = null!;

    private static string GetUserGroupSelectionText(IReadOnlyList<string?>? values)
    {
        return $"{values?.Count ?? 0} selected";
    }

    private void Cancel() => MudDialog.Cancel();

    private async Task Submit()
    {
        _isLoading = true;

        try
        {
            HttpResponseMessage response;
            if (User.Uid == null)
            {
                var createRequest = new CreateUserRequest(User.Email!, User.IsAdmin, User.UserGroups);
                response = await HttpClient.PostAsJsonAsync(
                    "Users",
                    createRequest,
                    GeneratedJsonContext.Default.CreateUserRequest
                );
            }
            else
            {
                var updateRequest = new UpdateUserRequest(User.Uid.Value, User.Email!, User.IsAdmin, User.UserGroups);
                response = await HttpClient.PutAsJsonAsync(
                    $"Users/{User.Uid}",
                    updateRequest,
                    GeneratedJsonContext.Default.UpdateUserRequest
                );
            }

            Snackbar.HandleResponse(response);

            if (response.IsSuccessStatusCode)
            {
                if (User.Uid == null)
                {
                    var created = await response.Content.ReadFromJsonAsync(
                        GeneratedJsonContext.Default.CreateUserResponse
                    );
                    if (created is { SetPasswordMailSent: false })
                    {
                        Snackbar.Add(
                            "The mail to set a password couldn't be sent. Use \"Reset password\" to give the user a password.",
                            Severity.Warning,
                            options => options.RequireInteraction = true
                        );
                    }
                }

                MudDialog.Close();
            }

            response.Dispose();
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
}
