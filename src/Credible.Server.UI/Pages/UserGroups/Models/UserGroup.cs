using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.UserGroups.Models;

public class UserGroup
{
    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.NameRequired)
    )]
    public string? Name { get; set; }

    public IReadOnlyCollection<Guid>? Roles { get; set; }

    public Guid? Uid { get; set; }

    public IReadOnlyCollection<Guid>? Users { get; set; }
}
