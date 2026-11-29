namespace Credible.Shared.Models.Permissions;

/// <summary>
/// A folder permission to add (without <paramref name="Uid"/>) or keep.
/// </summary>
/// <param name="Uid">The permission's uid, or null for a new one.</param>
/// <param name="ObjectUid">The user, group or client.</param>
/// <param name="Type">Whether it's for a user, a group or a client.</param>
/// <param name="Level">The level it grants.</param>
/// <param name="EnvironmentUids">The environments the permission is limited to; empty (or null) for every
/// environment.</param>
public sealed record PermissionUpdateItem(
    Guid? Uid,
    Guid ObjectUid,
    PermissionType Type,
    PermissionLevel Level,
    IReadOnlyList<Guid>? EnvironmentUids = null
);
