namespace Credible.Shared.Models.Permissions;

public record PermissionListItem(Guid Uid, PermissionType Type, Guid ObjectUid, string Name, PermissionLevel Level);
