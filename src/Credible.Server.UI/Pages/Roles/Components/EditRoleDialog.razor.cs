using Credible.Server.UI.Extensions;
using Credible.Server.UI.Pages.Roles.Models;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Roles;

namespace Credible.Server.UI.Pages.Roles.Components;

public partial class EditRoleDialog
{
    private readonly string _formId = $"form-{Guid.NewGuid():N}";
    private ErrorResponse? _error;
    private bool _isLoading;
    private Role? _role;

    [CascadingParameter]
    public IDialogInstance Dialog { get; set; } = null!;

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    /// <summary>
    /// The role to edit, or null to create one.
    /// </summary>
    [Parameter]
    public Guid? RoleUid { get; set; }

    protected override async Task OnInitializedAsync()
    {
        if (RoleUid == null)
        {
            _role = new Role();
            return;
        }

        try
        {
            _isLoading = true;
            var response = await HttpClient.GetFromJsonAsync(
                $"Roles/{RoleUid}",
                GeneratedJsonContext.Default.RoleDetailResponse
            );
            if (response != null)
            {
                _role = new Role
                {
                    Uid = response.Uid,
                    Name = response.Name,
                    Description = response.Description,
                };
                foreach (var permission in response.Permissions)
                {
                    _role.Levels[permission.Area] = permission.Level;
                }
            }
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
            await Dialog.CancelAsync();
        }
        finally
        {
            _isLoading = false;
        }
    }

    private static string GetHint(PermissionArea area) =>
        area switch
        {
            PermissionArea.Folders => RolesTexts.HintFolders,
            PermissionArea.Environments => RolesTexts.HintEnvironments,
            PermissionArea.Audit => RolesTexts.HintAudit,
            _ => RolesTexts.HintDefault,
        };

    private static string GetLabel(PermissionArea area) =>
        area switch
        {
            PermissionArea.Audit => RolesTexts.AreaAudit,
            PermissionArea.Clients => RolesTexts.AreaClients,
            PermissionArea.Environments => RolesTexts.AreaEnvironments,
            PermissionArea.Folders => RolesTexts.AreaFolders,
            PermissionArea.UserGroups => CommonTexts.UserGroups,
            PermissionArea.Users => CommonTexts.Users,
            _ => area.ToString(),
        };

    private Task CancelAsync() => Dialog.CancelAsync();

    private async Task SubmitAsync()
    {
        _error = null;

        if (_role == null)
        {
            return;
        }

        _isLoading = true;

        try
        {
            var permissions = _role
                .Levels.Where(l => l.Value > PermissionLevel.None)
                .Select(l => new AreaPermission(l.Key, l.Value))
                .ToList();

            HttpResponseMessage response;
            if (_role.Uid == null)
            {
                response = await HttpClient.PostAsJsonAsync(
                    "Roles",
                    new CreateRoleRequest(_role.Name!, _role.Description, permissions),
                    GeneratedJsonContext.Default.CreateRoleRequest
                );
            }
            else
            {
                response = await HttpClient.PutAsJsonAsync(
                    $"Roles/{_role.Uid}",
                    new UpdateRoleRequest(_role.Uid.Value, _role.Name!, _role.Description, permissions),
                    GeneratedJsonContext.Default.UpdateRoleRequest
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
