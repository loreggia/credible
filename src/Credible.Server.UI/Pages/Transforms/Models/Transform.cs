using System.ComponentModel.DataAnnotations;

namespace Credible.Server.UI.Pages.Transforms.Models;

public class Transform
{
    public Transform() { }

    public Transform(Guid uid, string name, IEnumerable<TransformStep>? steps = null)
    {
        Uid = uid;
        Name = name;

        if (steps != null)
        {
            Steps.AddRange(steps);
            for (var i = 0; i < Steps.Count; i++)
            {
                Steps[i].Order = i;
            }
        }
    }

    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.NameRequired)
    )]
    public string? Name { get; set; }
    public List<TransformStep> Steps { get; } = [];
    public Guid? Uid { get; set; }
}
