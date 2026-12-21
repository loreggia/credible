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

    private static readonly Dictionary<string, string> NamesByTable = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AspNetRoleClaims"] = "Role claim",
        ["AspNetRoles"] = "Role",
        ["AspNetUserClaims"] = "User claim",
        ["AspNetUserLogins"] = "External login",
        ["AspNetUserRoles"] = "User role",
        ["AspNetUserTokens"] = "User token",
        ["AspNetUsers"] = "User",
        ["DataKey"] = "Data key",
        ["DataProtectionKeys"] = "Data protection key",
        ["Environment"] = "Environment",
        ["FederatedCredential"] = "Federated credential",
        ["Folder"] = "Folder",
        ["OpenIddictApplications"] = "Client",
        ["OpenIddictAuthorizations"] = "Authorization",
        ["OpenIddictScopes"] = "Scope",
        ["OpenIddictTokens"] = "Token",
        ["Permission"] = "Permission",
        ["PermissionEnvironment"] = "Permission environment",
        ["RolePermission"] = "Role permission",
        ["Secret"] = "Secret",
        ["SecretValue"] = "Secret value",
        ["SecretValueVersion"] = "Secret version",
        ["Setting"] = "Setting",
        ["TokenCertificate"] = "Token certificate",
        ["Transforms"] = "Transform",
        ["TransformSteps"] = "Transform step",
        ["User_UserGroup"] = "Group member",
        ["UserGroup"] = "User group",
        ["UserGroup_Role"] = "User group role",
    };

    /// <summary>
    /// The names of all entities, sorted.
    /// </summary>
    public static IReadOnlyList<string> Names { get; } = NamesByTable.Values.Distinct().Order().ToList();

    /// <summary>
    /// Gets the name of the entity stored in <paramref name="table"/>, or the table's name if it has none.
    /// </summary>
    public static string? GetName(string? table) => table == null ? null : NamesByTable.GetValueOrDefault(table, table);

    /// <summary>
    /// Gets the tables of the entities whose name, or whose table's name, contains <paramref name="value"/>, ignoring
    /// case.
    /// </summary>
    public static IReadOnlyList<string> FindTables(string value) =>
        NamesByTable
            .Where(e =>
                e.Value.Contains(value, StringComparison.OrdinalIgnoreCase)
                || e.Key.Contains(value, StringComparison.OrdinalIgnoreCase)
            )
            .Select(e => e.Key)
            .ToList();

    /// <summary>
    /// Gets the tables of the entity named <paramref name="name"/>, ignoring case; a name that isn't known is taken
    /// as a table's name.
    /// </summary>
    public static IReadOnlyList<string> GetTables(string name)
    {
        var tables = NamesByTable
            .Where(e => string.Equals(e.Value, name, StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Key)
            .ToList();
        return tables.Count > 0 ? tables : [name];
    }
}
