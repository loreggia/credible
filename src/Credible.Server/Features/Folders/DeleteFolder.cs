using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using MediatR;

namespace Credible.Server.Features.Folders;

public static class DeleteFolder
{
    public sealed class Handler : IRequestHandler<DeleteFolderRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<Unit> Handle(DeleteFolderRequest request, CancellationToken cancellationToken)
        {
            await _permissionService.RequireFolderPermissionAsync(request.Uid, PermissionLevel.Write, cancellationToken);

            var secret = await _dbContext.Folders.FindByIdAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            _dbContext.Folders.Remove(secret);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }
}
