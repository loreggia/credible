using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets
{
    public static class GetSecretFile
    {
        public sealed class Handler : IRequestHandler<GetSecretFileRequest, GetSecretFileResponse>
        {
            private readonly ApplicationDbContext _dbContext;
            private readonly IPermissionService _permissionService;

            public Handler(ApplicationDbContext dbContext, IPermissionService permissionService)
            {
                _dbContext = dbContext;
                _permissionService = permissionService;
            }

            public async Task<GetSecretFileResponse> Handle(GetSecretFileRequest request, CancellationToken cancellationToken)
            {
                var file = await _dbContext
                    .SecretFiles
                    .Select(f => new
                    {
                        f.Uid,
                        f.Name,
                        f.ContentType,
                        f.Content,
                        FolderUid = f.Secret.Folder.Uid
                    })
                    .FirstOrDefaultAsync(f => f.Uid == request.Uid, cancellationToken)
                    ?? throw ApiException.NotFound();

                await _permissionService.RequireFolderPermissionAsync(file.FolderUid, PermissionLevel.Read, cancellationToken);

                return new GetSecretFileResponse(file.Name, file.ContentType, new MemoryStream(file.Content));
            }
        }
    }
}
