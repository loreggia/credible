using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.Users.Models;

public class User
{
    [Required]
    public string? Email { get; set; }

    public bool IsAdmin { get; set; }

    public Guid? Uid { get; set; }

    public IEnumerable<Guid>? UserGroups { get; set; }
}
