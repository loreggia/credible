using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components;

namespace Credible.Server.UI.Components
{
    public class Permission
    {
        public Permission(PermissionType type, Guid objectUid, string name, PermissionLevel? level)
        {
            Type = type;
            ObjectUid = objectUid;
            Name = name;
            Level = level;
        }

        public PermissionLevel? Level { get; set; }
        public string Name { get; }
        public Guid ObjectUid { get; }
        public PermissionType Type { get; }
    }

    public partial class PermissionSelection
    {
        private bool _isExpanded;
        private string? _searchValue;

        [Parameter]
        public string EmptyText { get; set; } = "No records found.";

        [Parameter]
        public string? Label { get; set; }

        [Parameter]
        public IEnumerable<Permission>? Permissions { get; set; }

        private void OnIsExpandedChanged(bool value)
        {
            _isExpanded = value;
        }

        private void OnSearchValueChanged(string value)
        {
            _searchValue = value;
        }
    }
}
