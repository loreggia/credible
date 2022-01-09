using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.UserGroups.Models;

public class UserGroup
{
    [Required]
    public string? Name { get; set; }

    public Guid? Uid { get; set; }

    public IEnumerable<Guid>? Users { get; set; }
}
