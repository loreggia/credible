using System.ComponentModel.DataAnnotations;
using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Secrets.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Pages.Secrets.Components;

public partial class EditFolderDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private bool _isLoading;

    [Parameter, Required]
    public Folder Folder { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    private Task CancelAsync() => Dialog.CancelAsync();

    private async Task Submit()
    {
        try
        {
            _isLoading = true;

            HttpResponseMessage response;

            if (Folder.Uid == null)
            {
                var request = new CreateFolderRequest(Folder.Name!, Folder.ParentUid, Folder.IconName);
                response = await HttpClient.PostAsJsonAsync(
                    "Folders",
                    request,
                    GeneratedJsonContext.Default.CreateFolderRequest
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
                    GeneratedJsonContext.Default.UpdateFolderRequest
                );
            }

            if (!response.IsSuccessStatusCode)
            {
                await Notifications.HandleResponseAsync(response);
                return;
            }

            if (Folder.Uid == null)
            {
                var createResponse = await response.Content.ReadFromJsonAsync(
                    GeneratedJsonContext.Default.CreateFolderResponse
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
                    GeneratedJsonContext.Default.UpdateFolderPermissionsRequest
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
