using MediatR;

namespace Credible.Shared.Models.Permissions;

public record FolderPermissionListRequest(Guid FolderUid, string? Filter) : IRequest<PermissionListResponse>;

public record PermissionListResponse(IEnumerable<PermissionListItem> Items);

public record PermissionListItem(PermissionType Type, Guid ObjectUid, string Name, PermissionLevel Level);
