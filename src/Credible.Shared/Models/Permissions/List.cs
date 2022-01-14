using MediatR;

namespace Credible.Shared.Models.Permissions;

public record FolderPermissionsListRequest(Guid? FolderUid) : IRequest<PermissionsListResponse>;

public record SecretPermissionsListRequest(Guid? FolderUid) : IRequest<PermissionsListResponse>;

public record PermissionsListResponse(IEnumerable<Permission> UserPermissions, IEnumerable<Permission> UserGroupPermissions);

public record Permission(Guid TargetUid, string Name, PermissionLevel Level);
