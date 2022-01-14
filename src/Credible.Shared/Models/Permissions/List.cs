using MediatR;

namespace Credible.Shared.Models.Permissions;

public record FolderPermissionListRequest(Guid? FolderUid) : IRequest<PermissionListResponse>;

public record SecretPermissionListRequest(Guid? FolderUid) : IRequest<PermissionListResponse>;

public record PermissionListResponse(IEnumerable<Permission> UserPermissions, IEnumerable<Permission> UserGroupPermissions);

public record Permission(Guid TargetUid, string Name, PermissionLevel Level);
