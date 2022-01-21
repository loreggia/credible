using System.Net.Http.Json;
using Credible.Server.UI.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Credible.Server.UI.Components
{
    public class Permission
    {
        public Permission(PermissionType type, Guid objectUid, string name, PermissionLevel level)
        {
            Type = type;
            ObjectUid = objectUid;
            Name = name;
            Level = level;
        }

        public PermissionLevel Level { get; set; }
        public string Name { get; }
        public Guid ObjectUid { get; }
        public PermissionType Type { get; }
    }

    public partial class PermissionSelection
    {
        private bool _isExpanded;
        private ObjectListItem? _newPermission;
        private MudForm _newPermissionForm = null!;
        private PermissionLevel _newPermissionLevel;
        private string? _searchValue;

        [Parameter]
        public string EmptyText { get; set; } = "No records found.";

        [Inject]
        public HttpClient HttpClient { get; set; } = null!;

        [Parameter]
        public string? Label { get; set; }

        [Parameter]
        public IEnumerable<Permission>? Permissions { get; set; }

        [Inject]
        public ISnackbar Snackbar { get; set; } = null!;

        private async Task AddPermissionAsync()
        {
            await _newPermissionForm.Validate();
            if (!_newPermissionForm.IsValid)
            {
                return;
            }
        }

        private void OnIsExpandedChanged(bool value)
        {
            _isExpanded = value;
        }

        private void OnSearchValueChanged(string value)
        {
            _searchValue = value;
        }

        private async Task<IEnumerable<ObjectListItem>> SearchObjects(string value)
        {
            try
            {
                var request = new ListRequest<ObjectListItem>(null, null, value);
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
    }
}
