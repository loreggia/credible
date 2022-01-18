using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class Update
{
    public sealed class Handler : IRequestHandler<FolderUpdateRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<Unit> Handle(FolderUpdateRequest request, CancellationToken cancellationToken)
        {
            var permission = await _permissionService.GetFolderPermissionAsync(request.Uid, cancellationToken);

            if (permission != PermissionLevel.Write)
            {
                throw ApiException.Forbidden();
            }

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            Folder? parent = null;
            if (request.ParentUid != null)
            {
                parent = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.ParentUid.Value, cancellationToken)
                    ?? throw ApiException.BadRequest();
            }

            folder.Name = request.Name;
            folder.Parent = parent;
            folder.Icon = request.Icon;

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Unit.Value;
        }
    }
}
