namespace Credible.Shared.Models.Permissions;

public record PermissionListItem(PermissionType Type, Guid ObjectUid, string Name, PermissionLevel Level);
