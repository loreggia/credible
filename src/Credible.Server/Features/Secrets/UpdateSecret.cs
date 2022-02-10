using System.Text;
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
            var secret = await _dbContext
                             .Secrets
                             .Include(s => s.Folder)
                             .FirstOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound();

            await _permissionService.RequireFolderPermissionAsync(secret.Folder.Uid, PermissionLevel.Read, cancellationToken);

            secret.Name = request.Name;

            if (request.Value != null)
            {
                secret.Value = Encoding.UTF8.GetBytes(request.Value);
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }
}
