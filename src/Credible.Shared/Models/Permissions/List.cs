using MediatR;

namespace Credible.Shared.Models.Permissions;

public record FolderPermissionListRequest(Guid? FolderUid) : IRequest<PermissionListResponse>;

public record SecretPermissionListRequest(Guid? FolderUid) : IRequest<PermissionListResponse>;

public record PermissionListResponse(IEnumerable<PermissionListItem> Items);

public record PermissionListItem(PermissionTarget Target, Guid TargetUid, string Name, PermissionLevel? Level);
