using System.Globalization;
using Credible.Shared.Resources;

namespace Credible.Shared.Models.Audit;

/// <summary>
/// The names of the entities in the audit log, by the table that stores them.
/// </summary>
public static class AuditEntities
{
    /// <summary>
    /// The user ID of the changes made by the server itself (e.g. on startup or by a background job), not by a user or
    /// a client.
    /// </summary>
    public const string SystemUserId = "Unknown";

    /// <summary>
    /// The name shown for <see cref="SystemUserId"/>.
    /// </summary>
    public const string SystemUserName = "System";

    /// <summary>
    /// The tables whose rows have a name, sorted. The names are the texts with the table's name as their key.
    /// </summary>
    public static IReadOnlyList<string> Tables { get; } =
    [
        "AspNetRoleClaims",
        "AspNetRoles",
        "AspNetUserClaims",
        "AspNetUserLogins",
        "AspNetUserRoles",
        "AspNetUserTokens",
        "AspNetUsers",
        "DataKey",
        "DataProtectionKeys",
        "Environment",
        "FederatedCredential",
        "Folder",
        "OpenIddictApplications",
        "OpenIddictAuthorizations",
        "OpenIddictScopes",
        "OpenIddictTokens",
        "Permission",
        "PermissionEnvironment",
        "RolePermission",
        "Secret",
        "SecretValue",
        "SecretValueVersion",
        "Setting",
        "TokenCertificate",
        "Transforms",
        "TransformSteps",
        "User_UserGroup",
        "UserGroup",
        "UserGroup_Role",
    ];

    /// <summary>
    /// Gets the name of the entity stored in <paramref name="table"/>, or the table's name if it has none.
    /// </summary>
    public static string? GetName(string? table) => GetName(table, CultureInfo.CurrentUICulture);

    /// <summary>
    /// Gets the tables of the entities whose name, or whose table's name, contains <paramref name="value"/>, ignoring
    /// case.
    /// </summary>
    public static IReadOnlyList<string> FindTables(string value) =>
        Tables
            .Where(t =>
                GetName(t)!.Contains(value, StringComparison.OrdinalIgnoreCase)
                || t.Contains(value, StringComparison.OrdinalIgnoreCase)
            )
            .ToList();

    /// <summary>
    /// Gets the tables of the entity with the English name <paramref name="name"/>, ignoring case; a name that isn't
    /// known is taken as a table's name.
    /// </summary>
    public static IReadOnlyList<string> GetTables(string name)
    {
        var tables = Tables
            .Where(t =>
                string.Equals(GetName(t, CultureInfo.InvariantCulture), name, StringComparison.OrdinalIgnoreCase)
            )
            .ToList();
        return tables.Count > 0 ? tables : [name];
    }

    private static string? GetName(string? table, CultureInfo culture)
    {
        var key = Tables.FirstOrDefault(t => string.Equals(t, table, StringComparison.OrdinalIgnoreCase));
        return key == null ? table : AuditEntityTexts.ResourceManager.GetString(key, culture);
    }
}
