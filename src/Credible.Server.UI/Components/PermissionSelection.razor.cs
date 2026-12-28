using Credible.Server.UI.Extensions;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Credible.Server.UI.Components;

public class Permission
{
    public Permission(
        Guid? uid,
        PermissionType type,
        Guid objectUid,
        string name,
        PermissionLevel level,
        IEnumerable<Guid>? environmentUids = null
    )
    {
        Uid = uid;
        Type = type;
        ObjectUid = objectUid;
        Name = name;
        Level = level;
        EnvironmentUids = environmentUids?.ToList() ?? [];
    }

    /// <summary>
    /// The environments the permission is limited to; empty for every environment.
    /// </summary>
    public List<Guid> EnvironmentUids { get; set; }

    public PermissionLevel Level { get; set; }
    public string Name { get; }
    public Guid ObjectUid { get; }
    public PermissionType Type { get; }
    public Guid? Uid { get; }
}

public partial class PermissionSelection
{
    private List<EnvironmentListItem> _environments = [];
    private readonly List<Permission> _filteredPermissions = [];
    private readonly List<Permission> _permissions = [];

    private bool _isExpanded;
    private bool _isLoadingPermissions;
    private ObjectListItem? _newPermission;
    private PermissionLevel _newPermissionLevel;
    private string? _searchValue;

    /// <summary>
    /// Shown when there are no permissions, "No records found." by default.
    /// </summary>
    [Parameter]
    public string? EmptyText { get; set; }

    [Parameter]
    public Guid? FolderUid { get; set; }

    [Inject]
    public HttpClient HttpClient { get; set; } = null!;

    [Parameter]
    public string? Label { get; set; }

    [Parameter]
    public IEnumerable<Permission>? Permissions { get; set; }

    [Parameter]
    public EventCallback<IEnumerable<Permission>?> PermissionsChanged { get; set; }

    [Inject]
    public INotificationService Notifications { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await Task.WhenAll(LoadEnvironmentsAsync(), LoadPermissionsAsync());
    }

    private static Icon GetPermissionIcon(PermissionType type)
    {
        return type switch
        {
            PermissionType.Client => new Icons.Regular.Size20.PlugConnected(),
            PermissionType.User => new Icons.Regular.Size20.Person(),
            PermissionType.UserGroup => new Icons.Regular.Size20.People(),
            _ => new Icons.Regular.Size20.Question(),
        };
    }

    private async Task AddPermissionAsync()
    {
        if (_newPermission == null)
        {
            return;
        }

        var existing = _permissions.Find(p => p.ObjectUid == _newPermission.Uid);
        if (existing != null)
        {
            existing.Level = _newPermissionLevel;
        }
        else
        {
            _permissions.Add(
                new Permission(null, _newPermission.Type, _newPermission.Uid, _newPermission.Name, _newPermissionLevel)
            );
            _permissions.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        }

        UpdateFilteredPermissions();

        await PermissionsChanged.InvokeAsync(_permissions);
    }

    private async Task LoadEnvironmentsAsync()
    {
        try
        {
            var response = await HttpClient.GetFromJsonAsync(
                "Environments",
                GeneratedJsonContext.Default.ListResponseEnvironmentListItem
            );
            _environments = response?.Items.ToList() ?? [];
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    private async Task OnEnvironmentsChangedAsync(Permission permission, IEnumerable<EnvironmentListItem> items)
    {
        permission.EnvironmentUids = items.Select(e => e.Uid).ToList();
        await PermissionsChanged.InvokeAsync(_permissions);
    }

    private IEnumerable<EnvironmentListItem> SelectedEnvironments(Permission permission) =>
        _environments.Where(e => permission.EnvironmentUids.Contains(e.Uid));

    private async Task LoadObjectsAsync(OptionsSearchEventArgs<ObjectListItem> args)
    {
        try
        {
            var request = new ObjectListRequest { Filter = args.Text };
            var response = await HttpClient.GetFromJsonAsync(
                "Permissions/Objects",
                request,
                GeneratedJsonContext.Default.ListResponseObjectListItem
            );
            args.Items = response?.Items ?? [];
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
    }

    private async Task LoadPermissionsAsync()
    {
        if (FolderUid == null)
        {
            return;
        }

        try
        {
            _isLoadingPermissions = true;
            StateHasChanged();

            var request = new FolderPermissionListRequest(FolderUid.Value);
            var response = await HttpClient.GetFromJsonAsync(
                $"Folders/{FolderUid}/Permissions",
                request,
                GeneratedJsonContext.Default.ListResponsePermissionListItem
            );

            if (response?.Items != null)
            {
                _permissions.Clear();
                _permissions.AddRange(
                    response.Items.Select(p => new Permission(
                        p.Uid,
                        p.Type,
                        p.ObjectUid,
                        p.Name,
                        p.Level,
                        p.EnvironmentUids
                    ))
                );
                UpdateFilteredPermissions();
            }

            await PermissionsChanged.InvokeAsync(_permissions);
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (Exception ex)
        {
            await Notifications.HandleExceptionAsync(ex);
        }
        finally
        {
            _isLoadingPermissions = false;
        }
    }

    private async Task OnDeletePermissionAsync(Permission permission)
    {
        _permissions.Remove(permission);
        UpdateFilteredPermissions();
        await PermissionsChanged.InvokeAsync(_permissions);
    }

    private void OnIsExpandedChanged(bool value)
    {
        _isExpanded = value;
    }

    private void OnSearchValueChanged(string? value)
    {
        _searchValue = value;
        UpdateFilteredPermissions();
    }

    private void UpdateFilteredPermissions()
    {
        _filteredPermissions.Clear();
        var filteredPermissions = !string.IsNullOrEmpty(_searchValue)
            ? _permissions.Where(p => p.Name.Contains(_searchValue, StringComparison.InvariantCultureIgnoreCase))
            : _permissions;
        _filteredPermissions.AddRange(filteredPermissions);
    }
}
