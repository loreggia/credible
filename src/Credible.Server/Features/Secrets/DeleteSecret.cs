using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using MediatR;

namespace Credible.Server.Features.Secrets;

public static class DeleteSecret
{
    public sealed class Handler : IRequestHandler<DeleteSecretRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<Unit> Handle(DeleteSecretRequest request, CancellationToken cancellationToken)
        {
            await _permissionService.RequireFolderPermissionAsync(request.Uid, PermissionLevel.Write, cancellationToken);

            var secret = await _dbContext.Secrets.FindByUidAsync(request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            _dbContext.Secrets.Remove(secret);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }
}
