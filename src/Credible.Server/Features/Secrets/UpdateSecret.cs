using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class UpdateSecret
{
    public sealed class Handler : IRequestHandler<UpdateSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<Unit> Handle(UpdateSecretRequest request, CancellationToken cancellationToken)
        {
            var query = await _dbContext
                             .Secrets
                             .Select(s => new
                             {
                                 Secret = s,
                                 FolderUid = s.Folder.Uid
                             })
                             .FirstOrDefaultAsync(x => x.Secret.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(query.FolderUid, PermissionLevel.Write, cancellationToken);

            var secret = query.Secret;

            secret.Name = request.Name;
            secret.Value = request.Value;

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }
}
