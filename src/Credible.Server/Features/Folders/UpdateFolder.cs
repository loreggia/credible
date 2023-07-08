using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class UpdateFolder
{
    public sealed class Handler : IRequestHandler<UpdateFolderRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IFolderService folderService, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
        }

        public async Task Handle(UpdateFolderRequest request, CancellationToken cancellationToken)
        {
            await _permissionService.RequireFolderPermissionAsync(request.Uid, PermissionLevel.Write, cancellationToken);

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            FolderEntity? newParent = null;
            if (request.ParentUid != null)
            {
                newParent = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.ParentUid.Value, cancellationToken)
                    ?? throw ApiException.BadRequest();
            }

            var oldParentId = folder.ParentId;
            var newParentId = newParent?.Id;

            folder.Name = request.Name;
            folder.Parent = newParent;
            folder.ParentId = newParentId;
            folder.Icon = request.Icon;
            folder.SortOrder = request.SortOrder;

            var siblings = await _dbContext
                .Folders
                .Where(f => f.ParentId == newParentId)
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

    public sealed class Validator : AbstractValidator<UpdateFolderRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty();
            RuleFor(x => x.ParentUid).NotEqual(Guid.Empty);
        }
    }
}
