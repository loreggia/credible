using System.ComponentModel.DataAnnotations;
using Credible.Shared.Models.Environments;

namespace Credible.Server.UI.Pages.Environments.Models;

/// <summary>
/// The form model of the environment dialog.
/// </summary>
public class EnvironmentModel
{
    [MaxLength(1000)]
    public string? Description { get; set; }

    [Required, MaxLength(EnvironmentNames.MaxLength)]
    [RegularExpression("^[A-Za-z0-9][A-Za-z0-9._-]*$", ErrorMessage = EnvironmentNames.Rule)]
    public string? Name { get; set; }

    public int SortOrder { get; set; }

    /// <summary>
    /// The environment's uid, or null for a new one.
    /// </summary>
    public Guid? Uid { get; set; }

    public static EnvironmentModel From(EnvironmentListItem item) =>
        new()
        {
            Uid = item.Uid,
            Name = item.Name,
            Description = item.Description,
            SortOrder = item.SortOrder,
        };
}
