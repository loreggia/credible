using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Users.Models;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Credible.Server.UI.Pages.Users.Components
{
    public partial class EditUserDialog
    {
        private bool _isLoading;
        private bool _isValid;

        [Inject]
        public HttpClient HttpClient { get; set; } = null!;

        [CascadingParameter]
        public MudDialogInstance MudDialog { get; set; } = null!;

        [Inject]
        public ISnackbar Snackbar { get; set; } = null!;

        [Parameter, Required]
        public User User { get; set; } = null!;

        [Parameter, Required]
        public IEnumerable<UserGroup> UserGroups { get; set; } = null!;

        private static string GetUserGroupSelectionText(List<string> values)
        {
            return $"{values.Count} selected";
        }

        private void Cancel() => MudDialog.Cancel();

        private async Task Submit()
        {
            try
            {
                _isLoading = true;
                StateHasChanged();

                HttpResponseMessage response;
                if (User.Uid == null)
                {
                    var createRequest = new CreateUserRequest(User.Email!, User.UserGroups);
                    response = await HttpClient.PostAsJsonAsync("Users", createRequest);
                }
                else
                {
                    var updateRequest = new UpdateUserRequest(User.Uid.Value, User.Email!, User.UserGroups);
                    response = await HttpClient.PutAsJsonAsync($"Users/{User.Uid}", updateRequest);
                }

                Snackbar.HandleResponse(response);

                MudDialog.Close(DialogResult.Ok(true));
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
}
