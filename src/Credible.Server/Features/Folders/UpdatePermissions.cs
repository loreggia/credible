using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class UpdatePermissions
{
    public sealed class Handler : ICommandHandler<UpdateFolderPermissionsRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, RequestValidator validator)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task HandleAsync(
            UpdateFolderPermissionsRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            await _permissionService.RequireFolderPermissionAsync(
                request.Uid,
                PermissionLevel.Write,
                cancellationToken
            );

            var folder = await _dbContext.Folders.FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            var existingPermissions = await _dbContext
                .Permissions.Where(p => p.FolderId == folder.Id)
                .ToListAsync(cancellationToken);

            foreach (var permissionItem in request.Permissions)
            {
                PermissionEntity? entity;

                if (permissionItem.Uid == null)
                {
                    entity = new PermissionEntity
                    {
                        Folder = folder,
                        Type = permissionItem.Type,
                        ObjectUid = permissionItem.ObjectUid,
                    };
                    await _dbContext.Permissions.AddAsync(entity, CancellationToken.None);
                }
                else
                {
                    entity = existingPermissions.Find(p => p.Uid == permissionItem.Uid.Value);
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

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            await _permissionService.RefreshCacheAsync();
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateFolderPermissionsRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Permissions).NotNull();
        }
    }
}
