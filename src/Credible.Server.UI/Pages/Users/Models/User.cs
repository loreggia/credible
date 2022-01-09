using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.Users.Models;

public class User
{
    [Required]
    public string? Email { get; set; }

    [Required]
    public string? Name { get; set; }

    public Guid? Uid { get; set; }
}
