using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class Create
{
    public class Handler : IRequestHandler<FolderCreateRequest, FolderCreateResponse>
    {
        private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, IClaimsPrincipalAccessor claimsPrincipalAccessor)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _claimsPrincipalAccessor = claimsPrincipalAccessor;
        }

        public async Task<FolderCreateResponse> Handle(FolderCreateRequest request, CancellationToken cancellationToken)
        {
            Folder? parent = null;

            if (request.ParentUid != null)
            {
                var parentPermission = await _permissionService.GetFolderPermissionAsync(request.ParentUid.Value);
                if (parentPermission != PermissionLevel.Write)
                {
                    throw ApiException.Forbidden();
                }

                parent = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.ParentUid.Value, cancellationToken);
                if (parent == null)
                {
                    throw ApiException.BadRequest();
                }
            }

            var folder = new Folder
            {
                Uid = Guid.NewGuid(),
                Name = request.Name,
                Parent = parent,
                Icon = request.Icon
            };
            await _dbContext.Folders.AddAsync(folder, cancellationToken);

            if (parent == null)
            {
                var permission = new Permission
                {
                    Folder = folder,
                    UserId = _claimsPrincipalAccessor.ClaimsPrincipal.GetUserId(),
                    Level = PermissionLevel.Write
                };
                await _dbContext.Permissions.AddAsync(permission, cancellationToken);

                _permissionService.ClearCache();
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new FolderCreateResponse(folder.Uid, folder.Name, parent?.Uid, folder.Icon);
        }
    }
}
