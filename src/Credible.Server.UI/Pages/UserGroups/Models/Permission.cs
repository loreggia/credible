using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.UserGroups.Models;

public class Permission
{
    [Required]
    public string? Name { get; set; }

    public Guid Uid { get; set; }
}
