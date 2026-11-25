using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class EditFolderDialog
{
    private bool _isLoading;
    private bool _isValid;

    [Parameter, Required]
    public Folder Folder { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IMudDialogInstance MudDialog { get; set; } = null!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = null!;

    private void Cancel() => MudDialog.Cancel();

    private async Task Submit()
    {
        try
        {
            _isLoading = true;
            StateHasChanged();

            HttpResponseMessage response;

            if (Folder.Uid == null)
            {
                var request = new CreateFolderRequest(Folder.Name!, Folder.ParentUid, Folder.IconName);
                response = await HttpClient.PostAsJsonAsync(
                    "Folders",
                    request,
                    GeneratedJsonContext.Web.CreateFolderRequest
                );
            }
            else
            {
                var request = new UpdateFolderRequest(
                    Folder.Uid.Value,
                    Folder.Name!,
                    Folder.ParentUid,
                    Folder.IconName,
                    Folder.SortOrder
                );
                response = await HttpClient.PutAsJsonAsync(
                    $"Folders/{Folder.Uid}",
                    request,
                    GeneratedJsonContext.Web.UpdateFolderRequest
                );
            }

            if (!response.IsSuccessStatusCode)
            {
                Snackbar.HandleResponse(response);
                return;
            }

            if (Folder.Uid == null)
            {
                var createResponse = await response.Content.ReadFromJsonAsync(
                    GeneratedJsonContext.Web.CreateFolderResponse
                );
                if (createResponse != null)
                {
                    Folder.Uid = createResponse.Uid;
                }
            }

            if (Folder.Uid != null && Folder.Permissions != null)
            {
                var permissions = Folder.Permissions.Select(p => new PermissionUpdateItem(
                    p.Uid,
                    p.ObjectUid,
                    p.Type,
                    p.Level
                ));
                var permissionsRequest = new UpdateFolderPermissionsRequest(Folder.Uid.Value, permissions);
                response = await HttpClient.PutAsJsonAsync(
                    $"Folders/{Folder.Uid}/Permissions",
                    permissionsRequest,
                    GeneratedJsonContext.Web.UpdateFolderPermissionsRequest
                );
            }

            Snackbar.HandleResponse(response);

            if (response.IsSuccessStatusCode)
            {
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
