using Credible.Shared.Models.Permissions;
using Microsoft.AspNetCore.Components;

namespace Credible.Server.UI.Components
{
    public class Permission<T>
    {
        public Permission(T target, string name, PermissionLevel level)
        {
            Target = target;
            Name = name;
            Level = level;
        }

        public PermissionLevel Level { get; set; }
        public string Name { get; }
        public T Target { get; }
    }

    public partial class PermissionSelection<T>
    {
        private bool _isExpanded;
        private string? _searchValue;

        [Parameter]
        public string EmptyText { get; set; } = "No records found.";

        [Parameter]
        public string? Label { get; set; }

        [Parameter]
        public IEnumerable<Permission<T>>? Permissions { get; set; }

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
