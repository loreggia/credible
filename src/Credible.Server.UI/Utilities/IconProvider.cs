using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Credible.Server.UI.Utilities;

public class IconProvider
{
    private readonly Dictionary<string, FieldInfo> _iconFields;
    private readonly string[] _iconNames;

    public IconProvider([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicFields)] Type iconsType)
    {
        var fields = iconsType
            .GetFields(BindingFlags.Static | BindingFlags.Public)
            .OrderBy(p => p.Name)
            .ToArray();
        _iconNames = fields.Select(NameSelector).ToArray();
        _iconFields = fields.ToDictionary(NameSelector);
    }

    public IReadOnlyList<string> IconNames => _iconNames;

    public string? GetIcon(string? name)
    {
        return name != null && _iconFields.TryGetValue(name, out var field)
            ? field.GetValue(null) as string
            : null;
    }

    private static string NameSelector(FieldInfo field)
    {
        return field.Name.Replace('_', 'i');
    }
}
