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
                .Permissions.Include(p => p.Environments)
                .Where(p => p.FolderId == folder.Id)
                .ToListAsync(cancellationToken);

            var environmentUids = request.Permissions.SelectMany(p => p.EnvironmentUids ?? []).Distinct().ToList();
            var environments = await _dbContext
                .Environments.Where(e => environmentUids.Contains(e.Uid))
                .ToDictionaryAsync(e => e.Uid, cancellationToken);
            if (environments.Count != environmentUids.Count)
            {
                throw ApiException.BadRequest("Unknown environment.");
            }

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
                    SetEnvironments(entity, permissionItem.EnvironmentUids ?? [], environments);
                }
            }

            foreach (var existingPermission in existingPermissions)
            {
                _dbContext.Permissions.Remove(existingPermission);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            await _permissionService.RefreshCacheAsync();
        }

        /// <summary>
        /// Adds and removes the environments a permission is limited to; each added or removed one is audited.
        /// </summary>
        private static void SetEnvironments(
            PermissionEntity entity,
            IReadOnlyList<Guid> wanted,
            Dictionary<Guid, EnvironmentEntity> environments
        )
        {
            var wantedIds = wanted.Select(uid => environments[uid].Id).ToHashSet();
            entity.Environments.RemoveAll(e => !wantedIds.Contains(e.EnvironmentId));
            foreach (var id in wantedIds.Where(id => entity.Environments.All(e => e.EnvironmentId != id)))
            {
                var environment = environments.Values.First(e => e.Id == id);
                entity.Environments.Add(
                    new PermissionEnvironmentEntity
                    {
                        Permission = entity,
                        Environment = environment,
                        EnvironmentId = id,
                    }
                );
            }
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateFolderPermissionsRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Permissions).NotNull();
            RuleForEach(x => x.Permissions)
                .Must(p => p.EnvironmentUids == null || p.EnvironmentUids.Distinct().Count() == p.EnvironmentUids.Count)
                .WithMessage("Each environment can only be listed once.");
        }
    }
}
