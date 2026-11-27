using System.ComponentModel.DataAnnotations;
using Credible.Server.UI.Components;

namespace Credible.Server.UI.Pages.Secrets.Models;

public class Folder
{
    public bool AllowEdit { get; set; }
    public List<Folder> Children { get; } = [];
    public string? IconName { get; set; }
    public bool IsExpanded { get; set; }
    public int ItemCount { get; set; }

    [Required]
    public string? Name { get; set; }
    public Folder? Parent { get; set; }
    public Guid? ParentUid { get; set; }
    public IEnumerable<Permission>? Permissions { get; set; }
    public int SortOrder { get; set; }
    public Guid? Uid { get; set; }
}
