namespace Credible.Server.UI.Pages.Transforms.Models;

public class TransformStep
{
    public TransformStep(Guid uid, string type, string? name)
    {
        Uid = uid;
        Type = type;
        Name = name;
    }

    public bool IsDragOverBottom { get; set; }
    public bool IsDragOverTop { get; set; }
    public string? Name { get; set; }
    public int Order { get; set; }
    public string Type { get; set; }
    public Guid Uid { get; set; }
}
