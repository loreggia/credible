using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// Lists the Fluent UI icons that can be picked for a folder and creates them by name.
/// </summary>
public class IconProvider
{
    private readonly Dictionary<string, Type> _iconTypes;
    private readonly string[] _iconNames;

    public IconProvider()
        : this(typeof(Icons.Regular.Size20)) { }

    /// <summary>
    /// Creates a provider for the icons nested in <paramref name="iconsType" />.
    /// </summary>
    /// <param name="iconsType">The class whose public nested <see cref="Icon" /> classes are the icons, e.g.
    /// <c>Icons.Regular.Size20</c>. Its members are kept by the trimmer.</param>
    public IconProvider([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type iconsType)
    {
        _iconTypes = iconsType
            .GetNestedTypes(BindingFlags.Public)
            .Where(t => t.IsAssignableTo(typeof(Icon)) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
            .ToDictionary(t => t.Name, StringComparer.Ordinal);
        _iconNames = _iconTypes.Keys.Order(StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<string> IconNames => _iconNames;

    /// <summary>
    /// Creates the icon with the given name.
    /// </summary>
    /// <param name="name">The icon's name, as listed in <see cref="IconNames" />.</param>
    /// <returns>The icon, or <c>null</c> for no or an unknown name (e.g. a name stored by an older version).</returns>
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2072",
        Justification = "The nested icon types and their constructors are kept by the annotation on the constructor."
    )]
    public Icon? GetIcon(string? name)
    {
        return name != null && _iconTypes.TryGetValue(name, out var type)
            ? (Icon?)Activator.CreateInstance(type)
            : null;
    }
}
