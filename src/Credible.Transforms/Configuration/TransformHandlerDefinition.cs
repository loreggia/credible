using System.ComponentModel.DataAnnotations;

namespace Credible.Transforms.Configuration;

public class TransformHandlerDefinition
{
    public TransformHandlerDefinition()
    {
        Type = new Lazy<Type?>(() => System.Type.GetType(TypeName, false));
    }

    public TransformHandlerDefinition(string name, Type type)
    {
        TypeName = type.AssemblyQualifiedName ?? throw new ArgumentException("Invalid handler type specified.", nameof(type));

        Name = name;
        Type = new Lazy<Type?>(() => type);
    }

    [Required]
    public string Name { get; set; } = null!;

    public Lazy<Type?> Type { get; }

    [Required]
    public string TypeName { get; set; } = null!;
}
