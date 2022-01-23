namespace Credible.Shared.Models.Permissions;

public sealed record ObjectListItem(PermissionType Type, Guid Uid, string Name);
