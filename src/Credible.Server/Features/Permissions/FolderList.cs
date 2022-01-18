using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Permissions;

public static class FolderList
{
    public sealed class Handler : IRequestHandler<FolderPermissionListRequest, PermissionListResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<PermissionListResponse> Handle(FolderPermissionListRequest request, CancellationToken cancellationToken)
        {
            var permission = await _permissionService.GetFolderPermissionAsync(request.FolderUid);

            if (permission == PermissionLevel.Deny)
            {
                throw ApiException.Forbidden();
            }

            var folder = await _dbContext.Folders.FindByIdAsync(request.FolderUid, cancellationToken)
                         ?? throw ApiException.NotFound();

            var folderIdStack = new Stack<long>();
            await GetFolderIdTree(folder.Id, folderIdStack, cancellationToken);
            var folderIds = folderIdStack.ToArray();

            var data = await _dbContext
                .Permissions
                .Where(p => folderIds.Contains(p.FolderId!.Value))
                .Select(p => new
                {
                    p.Level,
                    UserUid = (Guid?)p.User!.Uid,
                    UserName = p.User.Email,
                    UserGroupUid = (Guid?)p.UserGroup!.Uid,
                    UserGroupName = p.UserGroup.Name
                })
                .ToListAsync(cancellationToken);

            var items = data.Select(x =>
            {
                if (x.UserUid.HasValue)
                {
                    return new PermissionListItem(
                        PermissionType.User,
                        x.UserUid.Value,
                        x.UserName,
                        x.Level);
                }

                if (x.UserGroupUid.HasValue)
                {
                    return new PermissionListItem(
                        PermissionType.UserGroup,
                        x.UserGroupUid.Value,
                        x.UserGroupName,
                        x.Level);
                }

                throw ApiException.Error("Invalid permission state.");
            });

            return new PermissionListResponse(items);
        }

        private async Task GetFolderIdTree(long folderId, Stack<long> ids, CancellationToken cancellationToken)
        {
            ids.Push(folderId);

            var parentId = await _dbContext
                .Folders
                .Where(f => f.Id == folderId)
                .Select(f => f.ParentId)
                .SingleOrDefaultAsync(cancellationToken);

            if (parentId != null)
            {
                await GetFolderIdTree(parentId.Value, ids, cancellationToken);
            }
        }
    }
}
