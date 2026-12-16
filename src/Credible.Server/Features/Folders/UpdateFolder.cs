using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class UpdateFolder
{
    public sealed class Handler : ICommandHandler<UpdateFolderRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task HandleAsync(UpdateFolderRequest request, CancellationToken cancellationToken = default)
        {
            request = request with { Name = request.Name.Trim() };
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            await _permissionService.RequireFolderPermissionAsync(
                request.Uid,
                PermissionLevel.Write,
                cancellationToken
            );

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            FolderEntity? newParent = null;
            if (request.ParentUid != null)
            {
                newParent = await _dbContext.Folders.FirstOrDefaultAsync(
                    f => f.Uid == request.ParentUid.Value,
                    cancellationToken
                ) ?? throw ApiException.BadRequest();
            }

            var oldParentId = folder.ParentId;
            var newParentId = newParent?.Id;

            // moving needs Write where the folder goes, as creating it there would
            if (newParentId != oldParentId)
            {
                if (newParent != null)
                {
                    await _permissionService.RequireFolderPermissionAsync(
                        newParent.Uid,
                        PermissionLevel.Write,
                        cancellationToken
                    );
                }
                else
                {
                    await _permissionService.RequireAreaPermissionAsync(
                        PermissionArea.Folders,
                        PermissionLevel.Write,
                        cancellationToken
                    );
                }
            }

            // moving checks the name against the new siblings
            await FolderNames.EnsureNameIsFreeAsync(
                _dbContext,
                newParentId,
                request.Name,
                folder.Id,
                cancellationToken
            );

            folder.Name = request.Name;
            folder.Parent = newParent;
            folder.ParentId = newParentId;
            folder.Icon = request.Icon;
            folder.SortOrder = request.SortOrder;

            var siblings = await _dbContext
                .Folders.Where(f => f.ParentId == newParentId)
                .ToListAsync(cancellationToken);
            for (var i = folder.SortOrder; i < siblings.Count; i++)
            {
                siblings[i].SortOrder = i + 1;
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            if (newParentId != oldParentId)
            {
                await _dbContext.UpdateFolderSortOrder(oldParentId, cancellationToken);
            }

            await _folderService.RefreshCacheAsync();
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateFolderRequest>
    {
        public RequestValidator()
        {
            FolderNames.AddRules(this, x => x.Name);
            RuleFor(x => x.ParentUid).NotEqual(Guid.Empty);
        }
    }
}
