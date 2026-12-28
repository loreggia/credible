using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.Users.Models;

public class User
{
    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.EmailRequired)
    )]
    public string? Email { get; set; }

    public bool IsAdmin { get; set; }

    public Guid? Uid { get; set; }

    public IReadOnlyCollection<Guid>? Roles { get; set; }

    public IReadOnlyCollection<Guid>? UserGroups { get; set; }
}
