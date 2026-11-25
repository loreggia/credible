using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Features.Folders;

public static class DeleteFolder
{
    public sealed class Handler : ICommandHandler<DeleteFolderRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task HandleAsync(DeleteFolderRequest request, CancellationToken cancellationToken = default)
        {
            var folder = await _dbContext.Folders.FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(
                request.Uid,
                PermissionLevel.Write,
                cancellationToken
            );

            _dbContext.Folders.Remove(folder);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            await _dbContext.UpdateFolderSortOrder(folder.ParentId, CancellationToken.None);
        }
    }
}
