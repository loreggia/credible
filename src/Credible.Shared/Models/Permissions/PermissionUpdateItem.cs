namespace Credible.Shared.Models.Permissions;

public sealed record PermissionUpdateItem(Guid ObjectUid, PermissionType Type, PermissionLevel Level);
