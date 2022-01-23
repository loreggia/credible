using System.Text;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class CreateSecret
{
    public class Handler : IRequestHandler<CreateSecretRequest, CreateSecretResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<CreateSecretResponse> Handle(CreateSecretRequest request, CancellationToken cancellationToken)
        {
            await _permissionService.RequireFolderPermissionAsync(request.FolderUid, PermissionLevel.Write, cancellationToken);

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(f => f.Uid == request.FolderUid, cancellationToken)
                ?? throw ApiException.NotFound($"Folder {request.FolderUid} not found.");

            var secret = new SecretEntity
            {
                Folder = folder,
                Name = request.Name,
                Value = request.Value != null ? Encoding.UTF8.GetBytes(request.Value) : null
            };

            await _dbContext.Secrets.AddAsync(secret, cancellationToken);

            await _dbContext.SaveChangesAsync(cancellationToken);

            return new CreateSecretResponse(secret.Uid, secret.Name);
        }
    }
}
