using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

public static class CreateFolder
{
    public class Handler : IRequestHandler<CreateFolderRequest, CreateFolderResponse>
    {
        private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService,
            IClaimsPrincipalAccessor claimsPrincipalAccessor,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
            _claimsPrincipalAccessor = claimsPrincipalAccessor;
            _validator = validator;
        }

        public async Task<CreateFolderResponse> HandleAsync(
            CreateFolderRequest request,
            CancellationToken cancellationToken = default
        )
        {
            request = request with { Name = request.Name.Trim() };
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            FolderEntity? parent = null;

            if (request.ParentUid != null)
            {
                parent = await _dbContext.Folders.FirstOrDefaultAsync(
                    f => f.Uid == request.ParentUid.Value,
                    cancellationToken
                );
                if (parent == null)
                {
                    throw ApiException.BadRequest();
                }

                var parentPermission = await _permissionService.GetFolderPermissionAsync(
                    request.ParentUid.Value,
                    cancellationToken
                );
                if (parentPermission != PermissionLevel.Write)
                {
                    throw ApiException.Forbidden();
                }
            }
            else
            {
                await _permissionService.RequireAreaPermissionAsync(
                    PermissionArea.Folders,
                    PermissionLevel.Write,
                    cancellationToken
                );
            }

            await FolderNames.EnsureNameIsFreeAsync(_dbContext, parent?.Id, request.Name, null, cancellationToken);

            var sortOrder =
                parent != null
                    ? (
                        await _dbContext
                            .Folders.Where(f => f.ParentId == parent.Id)
                            .MaxAsync(f => (int?)f.SortOrder, cancellationToken)
                        ?? -1
                    ) + 1
                    : 0;

            var folder = new FolderEntity
            {
                Uid = Guid.NewGuid(),
                Name = request.Name,
                Parent = parent,
                Icon = request.Icon,
                SortOrder = sortOrder,
            };
            await _dbContext.Folders.AddAsync(folder, cancellationToken);

            if (parent == null)
            {
                var permission = new PermissionEntity
                {
                    Folder = folder,
                    ObjectUid = _claimsPrincipalAccessor.ClaimsPrincipal.GetUid()!.Value,
                    Level = PermissionLevel.Write,
                    Type = PermissionType.User,
                };
                await _dbContext.Permissions.AddAsync(permission, CancellationToken.None);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            // after saving, so the folder tree that finds secrets by path has the new folder
            await _folderService.RefreshCacheAsync();

            return new CreateFolderResponse(folder.Uid, folder.Name, parent?.Uid, folder.Icon, folder.SortOrder);
        }
    }

    public sealed class RequestValidator : AbstractValidator<CreateFolderRequest>
    {
        public RequestValidator()
        {
            FolderNames.AddRules(this, x => x.Name);
            RuleFor(x => x.ParentUid).NotEqual(Guid.Empty);
        }
    }
}
