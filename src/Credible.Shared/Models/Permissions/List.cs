using MediatR;

namespace Credible.Shared.Models.Permissions;

public record FolderPermissionListRequest(Guid FolderUid) : IRequest<PermissionListResponse>;

public record SecretPermissionListRequest(Guid SecretUid) : IRequest<PermissionListResponse>;

public record PermissionListResponse(IEnumerable<PermissionListItem> Items);

public record PermissionListItem(PermissionType Type, Guid ObjectUid, string Name, PermissionLevel? Level);
