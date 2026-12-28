using System.ComponentModel.DataAnnotations;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Pages.Roles.Models;

public class Role
{
    [MaxLength(
        1000,
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.TooLong)
    )]
    public string? Description { get; set; }

    /// <summary>
    /// The level per area; every area is listed, None where the role grants nothing.
    /// </summary>
    public Dictionary<PermissionArea, PermissionLevel> Levels { get; } =
        Enum.GetValues<PermissionArea>().ToDictionary(a => a, _ => PermissionLevel.None);

    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.NameRequired)
    )]
    [MaxLength(
        256,
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.TooLong)
    )]
    public string? Name { get; set; }

    public Guid? Uid { get; set; }
}
