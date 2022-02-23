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

        public async Task<Unit> Handle(UpdateFolderRequest request, CancellationToken cancellationToken)
        {
            await _permissionService.RequireFolderPermissionAsync(request.Uid, PermissionLevel.Write, cancellationToken);

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            FolderEntity? parent = null;
            if (request.ParentUid != null)
            {
                parent = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.ParentUid.Value, cancellationToken)
                    ?? throw ApiException.BadRequest();
            }

            folder.Name = request.Name;
            folder.Parent = parent;
            folder.Icon = request.Icon;

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            await _folderService.RefreshCacheAsync();

            return Unit.Value;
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
