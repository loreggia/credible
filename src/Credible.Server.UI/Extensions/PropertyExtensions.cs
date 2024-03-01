using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Credible.Server.UI.Extensions;

public static class PropertyExtensions
{
    private static readonly ConcurrentDictionary<Type, PropertyDescriptorCollection> _propertyCache = new();

    [RequiresUnreferencedCode("Gets the properties of the current object using TypeDescriptor.GetProperties")]
    public static void GetPropertyValues(this object? obj, IDictionary<string, object?> values)
    {
        values.Clear();

        if (obj == null)
        {
            return;
        }

        var properties = _propertyCache.GetOrAdd(obj.GetType(), TypeDescriptor.GetProperties);
        foreach (PropertyDescriptor property in properties)
        {
            values.Add(property.Name, property.GetValue(obj));
        }
    }

    [RequiresUnreferencedCode("Gets the properties of the current object using TypeDescriptor.GetProperties")]
    public static void SetPropertyValues(this object? obj, IDictionary<string, object?> values)
    {
        if (obj == null)
        {
            return;
        }

        var properties = _propertyCache.GetOrAdd(obj.GetType(), TypeDescriptor.GetProperties);
        foreach (PropertyDescriptor property in properties)
        {
            property.SetValue(obj, values[property.Name]);
        }
    }
}
