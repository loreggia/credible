using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Components
{
    public class Permission
    {
        public Permission(Guid? uid, PermissionType type, Guid objectUid, string name, PermissionLevel level)
        {
            Uid = uid;
            Type = type;
            ObjectUid = objectUid;
            Name = name;
            Level = level;
        }

        public PermissionLevel Level { get; set; }
        public string Name { get; }
        public Guid ObjectUid { get; }
        public PermissionType Type { get; }
        public Guid? Uid { get; }
    }

    public partial class PermissionSelection
    {
        private readonly List<Permission> _filteredPermissions = new();
        private readonly List<Permission> _permissions = new();

        private bool _isExpanded;
        private bool _isLoadingPermissions;
        private ObjectListItem? _newPermission;
        private PermissionLevel _newPermissionLevel;
        private bool _newPermissionValid;
        private string? _searchValue;

        [Parameter]
        public string EmptyText { get; set; } = "No records found.";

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
        public ISnackbar Snackbar { get; set; } = null!;

        protected override async Task OnInitializedAsync()
        {
            await LoadPermissionsAsync();
        }

        private static string GetPermissionIcon(Permission permission)
        {
            return permission.Type switch
            {
                PermissionType.Client => Icons.Filled.Apps,
                PermissionType.User => Icons.Filled.Person,
                PermissionType.UserGroup => Icons.Filled.Group,
                _ => Icons.Filled.QuestionMark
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
                _permissions.Add(new Permission(null, _newPermission.Type, _newPermission.Uid, _newPermission.Name, _newPermissionLevel));
                _permissions.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            }

            UpdateFilteredPermissions();

            await PermissionsChanged.InvokeAsync(_permissions);
        }

        private async Task<IEnumerable<ObjectListItem>> LoadObjectsAsync(string value)
        {
            try
            {
                var request = new ObjectListRequest
                {
                    Filter = value
                };
                var response = await HttpClient.GetFromJsonAsync<ListResponse<ObjectListItem>>("Permissions/Objects", request);
                if (response?.Items != null)
                {
                    return response.Items;
                }
            }
            catch (AccessTokenNotAvailableException ex)
            {
                ex.Redirect();
            }
            catch (Exception ex)
            {
                Snackbar.HandleException(ex);
            }

            return Enumerable.Empty<ObjectListItem>();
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

                var request = new FolderPermissionListRequest(FolderUid.Value, null);
                var response = await HttpClient.GetFromJsonAsync<PermissionListResponse>($"Folders/{FolderUid}/Permissions", request);

                if (response?.Items != null)
                {
                    _permissions.Clear();
                    _permissions.AddRange(response
                        .Items
                        .Select(p => new Permission(p.Uid, p.Type, p.ObjectUid, p.Name, p.Level))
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
                Snackbar.HandleException(ex);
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

        private void OnSearchValueChanged(string value)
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
}
