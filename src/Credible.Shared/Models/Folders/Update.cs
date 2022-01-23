using Credible.Shared.Models.Permissions;
using MediatR;

namespace Credible.Shared.Models.Folders;

public sealed record UpdateFolderRequest(Guid Uid, string Name, Guid? ParentUid, string? Icon) : IRequest;

public sealed record UpdateFolderPermissionsRequest(Guid Uid, IEnumerable<PermissionUpdateItem> Permissions) : IRequest;
