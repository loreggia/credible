namespace Credible.Shared.Models.Permissions;

public record FolderPermissionListRequest(Guid FolderUid) : ListRequest<PermissionListItem>;
