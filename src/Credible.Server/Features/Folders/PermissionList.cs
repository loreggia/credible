using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using MediatR;

namespace Credible.Server.Features.Permissions;

public static class PermissionList
{
    public sealed class Handler : IRequestHandler<FolderPermissionListRequest, PermissionListResponse>
    {
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;

        public Handler(IPermissionService permissionService, IFolderService folderService)
        {
            _permissionService = permissionService;
            _folderService = folderService;
        }

        public async Task<PermissionListResponse> Handle(FolderPermissionListRequest request, CancellationToken cancellationToken)
        {
            var permission = await _permissionService.GetFolderPermissionAsync(request.FolderUid, cancellationToken);

            if (permission == PermissionLevel.Deny)
            {
                throw ApiException.Forbidden();
            }

            var folder = await _folderService.GetFolderTreeAsync(request.FolderUid, cancellationToken)
                ?? throw ApiException.NotFound();

            IEnumerable<FolderPermission> permissions = folder.Permissions;

            if (!string.IsNullOrEmpty(request.Filter))
            {
                permissions = permissions.Where(p => p.ObjectName.Contains(request.Filter, StringComparison.InvariantCultureIgnoreCase));
            }

            var items = permissions.Select(p => new PermissionListItem(p.Uid, p.Type, p.ObjectUid, p.ObjectName, p.Level));

            return new PermissionListResponse(items);
        }
    }
}
