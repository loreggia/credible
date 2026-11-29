using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Metadata;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.DataAccess;

/// <summary>
/// Which values are left out of the audit log: those of properties with <see cref="ExcludeFromAuditAttribute"/>, and
/// the sensitive properties of the ASP.NET Identity, data protection and OpenIddict entities, which can't have the
/// attribute.
/// </summary>
public static class AuditRedaction
{
    /// <summary>
    /// Written to the audit log instead of a left out value.
    /// </summary>
    public const string RedactedValue = "***";

    // the properties of framework entities, by the (generic) type that declares them
    private static readonly HashSet<(Type Type, string Name)> FrameworkProperties =
    [
        (typeof(DataProtectionKey), nameof(DataProtectionKey.Xml)),
        (typeof(IdentityUser<>), nameof(IdentityUser.PasswordHash)),
        (typeof(IdentityUser<>), nameof(IdentityUser.SecurityStamp)),
        (typeof(IdentityUserToken<>), nameof(IdentityUserToken<long>.Value)),
        (
            typeof(OpenIddictEntityFrameworkCoreApplication<,,>),
            nameof(OpenIddictEntityFrameworkCoreApplication.ClientSecret)
        ),
        (typeof(OpenIddictEntityFrameworkCoreToken<,,>), nameof(OpenIddictEntityFrameworkCoreToken.Payload)),
        (typeof(OpenIddictEntityFrameworkCoreToken<,,>), nameof(OpenIddictEntityFrameworkCoreToken.ReferenceId)),
    ];

    /// <summary>
    /// Whether the values of <paramref name="property"/> are left out of the audit log.
    /// </summary>
    /// <param name="property">The property of an entity.</param>
    public static bool IsRedacted(IReadOnlyProperty property)
    {
        if (property.PropertyInfo is not { } propertyInfo)
        {
            return false;
        }

        if (propertyInfo.IsDefined(typeof(ExcludeFromAuditAttribute), inherit: true))
        {
            return true;
        }

        var declaringType = propertyInfo.DeclaringType!;
        if (declaringType.IsGenericType)
        {
            declaringType = declaringType.GetGenericTypeDefinition();
        }

        return FrameworkProperties.Contains((declaringType, propertyInfo.Name));
    }
}
