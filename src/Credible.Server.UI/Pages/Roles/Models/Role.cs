using System.ComponentModel.DataAnnotations;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Pages.Roles.Models;

public class Role
{
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// The level per area; every area is listed, Deny where the role grants nothing.
    /// </summary>
    public Dictionary<PermissionArea, PermissionLevel> Levels { get; } =
        Enum.GetValues<PermissionArea>().ToDictionary(a => a, _ => PermissionLevel.Deny);

    [Required, MaxLength(256)]
    public string? Name { get; set; }

    public Guid? Uid { get; set; }
}
