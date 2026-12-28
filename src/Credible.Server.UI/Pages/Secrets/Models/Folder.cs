using System.ComponentModel.DataAnnotations;
using Credible.Server.UI.Components;

namespace Credible.Server.UI.Pages.Secrets.Models;

public class Folder
{
    public bool AllowEdit { get; set; }

    /// <summary>
    /// Whether the user has a permission on the folder. A folder without one is listed only as the parent of one
    /// with: its name and place are shown, not its contents.
    /// </summary>
    public bool IsAccessible { get; set; } = true;
    public List<Folder> Children { get; } = [];
    public string? IconName { get; set; }
    public bool IsExpanded { get; set; }
    public int ItemCount { get; set; }

    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.NameRequired)
    )]
    public string? Name { get; set; }
    public Folder? Parent { get; set; }
    public Guid? ParentUid { get; set; }
    public IEnumerable<Permission>? Permissions { get; set; }
    public int SortOrder { get; set; }
    public Guid? Uid { get; set; }
}
