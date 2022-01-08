using System.Reflection;

namespace Credible.Server.UI.Utilities;

public class IconProvider
{
    private readonly string[] _iconNames;
    private readonly Dictionary<string, PropertyInfo> _iconProperties;
    private readonly object _iconSource;

    public IconProvider(object iconSource)
    {
        _iconSource = iconSource;
        var properties = iconSource
            .GetType()
            .GetProperties()
            .OrderBy(p => p.Name)
            .ToArray();
        _iconNames = properties.Select(NameSelector).ToArray();
        _iconProperties = properties.ToDictionary(NameSelector);
    }

    public IReadOnlyList<string> IconNames => _iconNames;

    public string? GetIcon(string? name)
    {
        return name != null && _iconProperties.TryGetValue(name, out var property)
            ? property.GetValue(_iconSource) as string
            : null;
    }

    private static string NameSelector(PropertyInfo property)
    {
        return property.Name.Replace('_', 'i');
    }
}
