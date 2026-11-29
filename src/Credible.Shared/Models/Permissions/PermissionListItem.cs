namespace Credible.Shared.Models.Permissions;

/// <summary>
/// A folder permission.
/// </summary>
/// <param name="Uid">The permission's uid.</param>
/// <param name="Type">Whether it's for a user, a group or a client.</param>
/// <param name="ObjectUid">The user, group or client.</param>
/// <param name="Name">The name of the user, group or client.</param>
/// <param name="Level">The level it grants.</param>
/// <param name="EnvironmentUids">The environments the permission is limited to; empty for every environment. Outside
/// them, the permission grants at most Read on the folder: its items and default values.</param>
public record PermissionListItem(
    Guid Uid,
    PermissionType Type,
    Guid ObjectUid,
    string Name,
    PermissionLevel Level,
    IReadOnlyList<Guid> EnvironmentUids
);
