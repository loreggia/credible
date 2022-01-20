using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using MediatR;

namespace Credible.Server.Features.Permissions;

public static class FolderList
{
    public sealed class Handler : IRequestHandler<PermissionListRequest, PermissionListResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, IFolderService folderService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _folderService = folderService;
        }

        public async Task<PermissionListResponse> Handle(PermissionListRequest request, CancellationToken cancellationToken)
        {
            var permission = await _permissionService.GetFolderPermissionAsync(request.FolderUid, cancellationToken);

            if (permission == PermissionLevel.Deny)
            {
                throw ApiException.Forbidden();
            }

            var folder = await _folderService.GetFolderTreeAsync(request.FolderUid, cancellationToken)
                ?? throw ApiException.NotFound();

            var items = folder.Permissions.Values.Select(p => new PermissionListItem(p.Type, p.ObjectUid, p.ObjectName, p.Level));

            return new PermissionListResponse(items);
        }
    }
}
