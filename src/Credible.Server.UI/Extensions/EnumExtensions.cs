using System.ComponentModel;

namespace Credible.Server.UI.Extensions;

public static class EnumExtensions
{
    public static string ToDescriptionString(this Enum value)
    {
        var field = value.GetType().GetField(value.ToString());
        if (field is null)
        {
            return value.ToString().ToLowerInvariant();
        }

        return
            Attribute.GetCustomAttributes(field, typeof(DescriptionAttribute), false)
                is DescriptionAttribute[] { Length: > 0 } attributes
            ? attributes[0].Description
            : value.ToString().ToLowerInvariant();
    }
}
