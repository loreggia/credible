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

            var folder = await _dbContext.Folders.FindByIdAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            var existingPermissions = await _dbContext
                .Permissions
                .Where(p => p.FolderId == folder.Id)
                .ToListAsync(cancellationToken);

            foreach (var permissionItem in request.Permissions)
            {
                PermissionEntity? entity;

                if (permissionItem.Uid == null)
                {
                    UserEntity? user = null;
                    UserGroupEntity? userGroup = null;

                    if (permissionItem.Type == PermissionType.User)
                    {
                        user = await _dbContext.Users.FindByIdAsync(permissionItem.ObjectUid, cancellationToken);
                    }

                    if (permissionItem.Type == PermissionType.UserGroup)
                    {
                        userGroup = await _dbContext.UserGroups.FindByIdAsync(permissionItem.ObjectUid, cancellationToken);
                    }

                    entity = new PermissionEntity
                    {
                        Folder = folder,
                        User = user,
                        UserGroup = userGroup
                    };
                    await _dbContext.Permissions.AddAsync(entity, cancellationToken);
                }
                else
                {
                    entity = existingPermissions.FirstOrDefault(p => p.Uid == permissionItem.Uid.Value);
                    if (entity != null)
                    {
                        existingPermissions.Remove(entity);
                    }
                }

                if (entity != null)
                {
                    entity.Level = permissionItem.Level;
                }
            }

            foreach (var existingPermission in existingPermissions)
            {
                _dbContext.Permissions.Remove(existingPermission);
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            await _permissionService.RefreshCacheAsync();

            return Unit.Value;
        }
    }
}
