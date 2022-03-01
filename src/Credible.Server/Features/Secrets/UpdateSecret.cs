using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class UpdateSecret
{
    public sealed class Handler : IRequestHandler<UpdateSecretInternalRequest>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
        }

        public async Task<Unit> Handle(UpdateSecretInternalRequest requestWrapper, CancellationToken cancellationToken)
        {
            var request = requestWrapper.Request;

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

            // delete files
            if (request.DeletedFiles != null)
            {
                var deletedFileUids = request.DeletedFiles.ToArray();
                var deletedFiles = await _dbContext
                    .SecretFiles
                    .Where(f => deletedFileUids.Contains(f.Uid))
                    .Select(f => new SecretFileEntity
                    {
                        Id = f.Id
                    })
                    .ToListAsync(cancellationToken);
                _dbContext.RemoveRange(deletedFiles);
            }

            // handle file upload
            if (requestWrapper.Files.Count > 0)
            {
                await using var ms = new MemoryStream();
                foreach (var formFile in requestWrapper.Files)
                {
                    ms.SetLength(0);
                    await formFile.CopyToAsync(ms, cancellationToken);
                    var file = new SecretFileEntity
                    {
                        Secret = secret,
                        Name = formFile.FileName,
                        ContentType = formFile.ContentType,
                        Content = ms.ToArray()
                    };
                    await _dbContext.SecretFiles.AddAsync(file, cancellationToken);
                }
            }

            await _dbContext.SaveChangesAsync(CancellationToken.None);

            return Unit.Value;
        }
    }

    public record UpdateSecretInternalRequest(UpdateSecretRequest Request, IFormFileCollection Files) : IRequest;
}
