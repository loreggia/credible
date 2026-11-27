using Credible.Shared.Models.Permissions;

namespace Credible.Shared.Models.Account;

/// <summary>
/// What the current user may do in the admin UI.
/// </summary>
/// <param name="IsAdmin">Whether the user is an administrator.</param>
/// <param name="Areas">The level the user has on each area.</param>
public record AccountPermissionsResponse(bool IsAdmin, IReadOnlyList<AreaPermission> Areas);
