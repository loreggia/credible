using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Credible.Shared.Extensions;

public static class ObjectExtensions
{
    [RequiresUnreferencedCode("Uses reflection to parse the object.")]
    public static IDictionary<string, TValue?> ToDictionary<TValue>(
        this object? obj,
        Func<object?, TValue?> valueSelector,
        Func<string, string>? keySelector = null
    )
    {
        var result = new Dictionary<string, TValue?>();

        if (obj != null)
        {
            var type = obj.GetType();
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var key = keySelector?.Invoke(property.Name) ?? property.Name;
                var value = valueSelector(property.GetValue(obj));
                result.Add(key, value);
            }
        }

        return result;
    }
}
