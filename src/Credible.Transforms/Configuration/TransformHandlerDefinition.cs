using System.ComponentModel.DataAnnotations;

namespace Credible.Transforms.Configuration;

public class TransformHandlerDefinition
{
    public TransformHandlerDefinition()
    {
        Type = new Lazy<Type?>(() => System.Type.GetType(TypeName, false));
        OptionsType = new Lazy<Type?>(GetOptionsType);
    }

    public TransformHandlerDefinition(string name, Type type)
    {
        TypeName = type.AssemblyQualifiedName
            ?? throw new ArgumentException("Invalid handler type specified.", nameof(type));

        Name = name;
        Type = new Lazy<Type?>(() => type);
        OptionsType = new Lazy<Type?>(GetOptionsType);
    }

    [Required]
    public string Name { get; set; } = null!;

    public Lazy<Type?> OptionsType { get; }

    public Lazy<Type?> Type { get; }

    [Required]
    public string TypeName { get; set; } = null!;

    private Type? GetOptionsType()
    {
        if (Type.Value == null)
        {
            return null;
        }

        var genericHandlerInterface = typeof(ITransformHandler<>);
        var handlerInterface = Array.Find(Type.Value.GetInterfaces(), i =>
            i.GetGenericTypeDefinition() == genericHandlerInterface
        );

        return handlerInterface?.GetGenericArguments()[0];
    }
}
