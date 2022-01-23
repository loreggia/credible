using System.Text;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class CreateSecret
{
    public class Handler : IRequestHandler<CreateSecretRequest, CreateSecretResponse>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<CreateSecretResponse> Handle(CreateSecretRequest request, CancellationToken cancellationToken)
        {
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
