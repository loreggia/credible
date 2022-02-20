using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.UserGroups.Models;
using Credible.Shared.Models.UserGroups;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Credible.Server.UI.Pages.UserGroups.Components
{
    public partial class EditUserGroupDialog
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
        public UserGroup UserGroup { get; set; } = null!;

        [Parameter, Required]
        public IEnumerable<User> Users { get; set; } = null!;

        private static string GetUserSelectionText(List<string> values)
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
                if (UserGroup.Uid == null)
                {
                    var createRequest = new CreateUserGroupRequest(UserGroup.Name!, UserGroup.Users);
                    response = await HttpClient.PostAsJsonAsync("UserGroups", createRequest);
                }
                else
                {
                    var updateRequest = new UpdateUserGroupRequest(UserGroup.Uid.Value, UserGroup.Name!, UserGroup.Users);
                    response = await HttpClient.PutAsJsonAsync($"UserGroups/{UserGroup.Uid}", updateRequest);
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
