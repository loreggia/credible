namespace Credible.Shared.Models.Roles;

/// <summary>
/// A role in the role list.
/// </summary>
/// <param name="Uid">The role's uid.</param>
/// <param name="Name">The role's name.</param>
/// <param name="Description">An optional description.</param>
/// <param name="IsBuiltIn">Whether this is the built-in administrator role, which can't be changed.</param>
public record RoleListItem(Guid Uid, string Name, string? Description, bool IsBuiltIn);
