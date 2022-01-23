using MediatR;

namespace Credible.Shared.Models.Permissions;

public record FolderPermissionListRequest(Guid FolderUid, string? Filter) : IRequest<PermissionListResponse>;
