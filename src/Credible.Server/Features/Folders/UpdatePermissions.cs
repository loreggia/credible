using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class UpdatePermissions
{
    public sealed class Handler : IRequestHandler<UpdateFolderPermissionsRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<Unit> Handle(UpdateFolderPermissionsRequest request, CancellationToken cancellationToken)
        {
            await _permissionService.RequireFolderPermissionAsync(request.Uid, PermissionLevel.Write, cancellationToken);

            //if (!request.Permissions.Any())
            //{
            //    return Unit.Value;
            //}

            var folder = await _dbContext.Folders.FindByIdAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            var query = _dbContext
                .Permissions
                .Where(p => p.FolderId == folder.Id);

            foreach (var permissionItem in request.Permissions)
            {
                var permission = await FindPermissionAsync(query, permissionItem.Type, permissionItem.ObjectUid, cancellationToken) ??
                                 await CreatePermissionAsync(folder, permissionItem.Type, permissionItem.ObjectUid, cancellationToken);

                permission.Level = permissionItem.Level;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }

        private static async Task<PermissionEntity?> FindPermissionAsync(IQueryable<PermissionEntity> query, PermissionType type, Guid objectUid, CancellationToken cancellationToken)
        {
            query = type == PermissionType.User
                ? query.Where(p => p.User!.Uid == objectUid)
                : query.Where(p => p.UserGroup!.Uid == objectUid);
            return await query.FirstOrDefaultAsync(cancellationToken);
        }

        private async Task<PermissionEntity> CreatePermissionAsync(FolderEntity folder, PermissionType type, Guid objectUid, CancellationToken cancellationToken)
        {
            var permission = new PermissionEntity
            {
                Folder = folder
            };

            if (type == PermissionType.User)
            {
                permission.User = await _dbContext.Users.FindByIdAsync(objectUid, cancellationToken)
                                  ?? throw ApiException.BadRequest($"User {objectUid} does not exist.");
            }
            else if (type == PermissionType.UserGroup)
            {
                permission.UserGroup = await _dbContext.UserGroups.FindByIdAsync(objectUid, cancellationToken)
                                  ?? throw ApiException.BadRequest($"User group {objectUid} does not exist.");
            }

            await _dbContext.Permissions.AddAsync(permission, cancellationToken);

            return permission;
        }
    }
}
