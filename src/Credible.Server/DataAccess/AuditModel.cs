using System.Reflection;
using Credible.Server.DataAccess.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.DataAccess;

/// <summary>
/// What the database model says about the tables and values in the audit log, which stores them by name.
/// </summary>
public sealed class AuditModel
{
    // the members of IEntity: the entry itself says who made the change and when
    private static readonly HashSet<string> EntityProperties = typeof(IEntity)
        .GetInterfaces()
        .Append(typeof(IEntity))
        .SelectMany(i => i.GetProperties())
        .Select(p => p.Name)
        .ToHashSet();

    // the properties of framework entities, which can't have the attribute, by the generic type that declares them
    private static readonly HashSet<(Type Type, string Name)> HiddenFrameworkProperties =
    [
        (typeof(IdentityUser<>), nameof(IdentityUser.SecurityStamp)),
        (typeof(IdentityUser<>), nameof(IdentityUser.NormalizedEmail)),
        (typeof(IdentityUser<>), nameof(IdentityUser.NormalizedUserName)),
        (typeof(IdentityRole<>), nameof(IdentityRole.NormalizedName)),
    ];

    private readonly Dictionary<string, IEntityType> _entityTypes = new(StringComparer.OrdinalIgnoreCase);

    public AuditModel(IModel model)
    {
        foreach (var entityType in model.GetEntityTypes())
        {
            if (entityType.GetTableName() is { } table)
            {
                _entityTypes.TryAdd(table, entityType);
            }
        }
    }

    /// <summary>
    /// Gets the entity stored in <paramref name="table"/>, or <c>null</c> if the table no longer exists.
    /// </summary>
    public IEntityType? Find(string? table) => table == null ? null : _entityTypes.GetValueOrDefault(table);

    /// <summary>
    /// Gets the table that stores <paramref name="entity"/>, as the audit log names it.
    /// </summary>
    public static string GetTable(IModel model, Type entity) =>
        model.FindEntityType(entity)?.GetTableName()
        ?? throw new ArgumentException($"{entity} isn't stored in a table.", nameof(entity));

    /// <inheritdoc cref="GetTable"/>
    public static string GetTable<TEntity>(IModel model) => GetTable(model, typeof(TEntity));

    /// <summary>
    /// Whether the audit log doesn't show <paramref name="property"/>, since it says nothing to a reader.
    /// </summary>
    public static bool IsHidden(IReadOnlyProperty property)
    {
        if (property.IsConcurrencyToken || EntityProperties.Contains(property.Name))
        {
            return true;
        }

        // e.g. the data key a value is encrypted with
        if (GetReference(property) is { } reference && reference.ClrType.IsDefined(typeof(ExcludeFromAuditAttribute)))
        {
            return true;
        }

        return property.PropertyInfo is { } propertyInfo
            && (
                propertyInfo.IsDefined(typeof(HideInAuditAttribute), inherit: true)
                || HiddenFrameworkProperties.Contains((GetDeclaringType(propertyInfo), propertyInfo.Name))
            );
    }

    /// <summary>
    /// Gets the entity a foreign key refers to, or <c>null</c> if <paramref name="property"/> isn't one.
    /// </summary>
    public static IReadOnlyEntityType? GetReference(IReadOnlyProperty property) =>
        property.GetContainingForeignKeys().FirstOrDefault()?.PrincipalEntityType;

    /// <summary>
    /// Whether the property holds the UID of the user, group or client a permission is granted to.
    /// </summary>
    public static bool IsGrantee(IReadOnlyProperty property) =>
        property.DeclaringType.ClrType == typeof(PermissionEntity)
        && property.Name == nameof(PermissionEntity.ObjectUid);

    /// <summary>
    /// Whether the property's text can be JSON: OpenIddict stores lists and objects that way.
    /// </summary>
    public static bool IsJsonText(IReadOnlyProperty property) =>
        property.ClrType == typeof(string)
        && property.PropertyInfo?.DeclaringType?.Assembly == typeof(OpenIddictEntityFrameworkCoreApplication).Assembly;

    private static Type GetDeclaringType(PropertyInfo property) =>
        property.DeclaringType is { IsGenericType: true } type
            ? type.GetGenericTypeDefinition()
            : property.DeclaringType!;
}
