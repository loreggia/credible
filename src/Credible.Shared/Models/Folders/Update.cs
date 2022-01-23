using Credible.Shared.Models.Permissions;
using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record FolderUpdateRequest(Guid Uid, string Name, Guid? ParentUid, string? Icon) : IRequest;

public sealed record FolderUpdatePermissionsRequest(Guid Uid, IEnumerable<PermissionUpdateItem> Permissions) : IRequest;
