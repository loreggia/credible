using System.Globalization;
using Credible.Server.Resources;

namespace Credible.Server.Extensions;

public static class EnumExtensions
{
    /// <summary>
    /// Gets the name of a value as it's shown: the text with the type's and the value's name as its key, e.g.
    /// <c>PermissionLevelRead</c>, or the value's name if there is none.
    /// </summary>
    /// <param name="value">The value.</param>
    public static string GetDisplayName(this Enum value) =>
        EnumTexts.ResourceManager.GetString($"{value.GetType().Name}{value}", CultureInfo.CurrentUICulture)
        ?? value.ToString();
}
