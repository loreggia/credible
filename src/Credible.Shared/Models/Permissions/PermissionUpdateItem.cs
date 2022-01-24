namespace Credible.Shared.Models.Permissions;

public sealed record PermissionUpdateItem(Guid? Uid, Guid ObjectUid, PermissionType Type, PermissionLevel Level);
