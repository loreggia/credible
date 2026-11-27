namespace Credible.Shared.Models.Permissions;

/// <summary>
/// The level granted on one <see cref="PermissionArea"/>.
/// </summary>
/// <param name="Area">The area.</param>
/// <param name="Level">The level on the area.</param>
public record AreaPermission(PermissionArea Area, PermissionLevel Level);
