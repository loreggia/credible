using System.ComponentModel.DataAnnotations;
using Credible.Shared.Models.Environments;
using Credible.Shared.Resources;

namespace Credible.Server.UI.Pages.Environments.Models;

/// <summary>
/// The form model of the environment dialog.
/// </summary>
public class EnvironmentModel
{
    [MaxLength(
        1000,
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.TooLong)
    )]
    public string? Description { get; set; }

    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.NameRequired)
    )]
    [MaxLength(
        EnvironmentNames.MaxLength,
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.TooLong)
    )]
    [RegularExpression(
        "^[A-Za-z0-9][A-Za-z0-9._-]*$",
        ErrorMessageResourceType = typeof(EnvironmentNameTexts),
        ErrorMessageResourceName = nameof(EnvironmentNameTexts.Rule)
    )]
    public string? Name { get; set; }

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
        };
}
