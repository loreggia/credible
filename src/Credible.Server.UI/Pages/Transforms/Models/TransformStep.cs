using Credible.Shared;

namespace Credible.Server.UI.Pages.Transforms.Models;

public class TransformStep
{
    public TransformStep()
    {
        Options = new();
    }

    public TransformStep(Guid uid, string type, string? name, IDictionary<string, string?>? options)
    {
        Uid = uid;
        Type = type;
        Name = name;
        Options = new DefaultValueDictionary<string, string?>(options);
    }

    public string? Name { get; set; }
    public DefaultValueDictionary<string, string?> Options { get; }
    public int Order { get; set; }
    public string? Type { get; set; }
    public Guid? Uid { get; set; }
}
