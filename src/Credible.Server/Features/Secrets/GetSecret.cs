using System.Text;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class GetSecret
{
    public sealed class Handler : IRequestHandler<GetSecretRequest, GetSecretResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;

        public Handler(ApplicationDbContext dbContext, IFolderService folderService, IPermissionService permissionService)
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
        }

        public async Task<GetSecretResponse> Handle(GetSecretRequest request, CancellationToken cancellationToken)
        {
            var pathElements = request.Path.Split('/');
            var folderNames = pathElements[..^1];
            var secretName = pathElements[^1];

            Folder folder = await _folderService.GetFolderTreeAsync(null, cancellationToken)
                            ?? throw ApiException.NotFound();

            foreach (var folderName in folderNames)
            {
                folder = folder
                    .Children
                    .FirstOrDefault(f => string.Equals(f.Name, folderName, StringComparison.InvariantCultureIgnoreCase))
                    ?? throw ApiException.NotFound($"The folder {folder.Name}/{folderName} does not exist.");
            }

            await _permissionService.RequireFolderPermissionAsync(folder.Uid, PermissionLevel.Read, cancellationToken);

            var secret = await _dbContext.Secrets.FirstOrDefaultAsync(s => s.FolderId == folder.Id && EF.Functions.Like(s.Name, secretName), cancellationToken)
                ?? throw ApiException.NotFound($"The secret {folder.Name}/{secretName} does not exist.");

            var value = secret.Value != null ? Encoding.UTF8.GetString(secret.Value) : null;
            return new GetSecretResponse(secret.Uid, secret.Name, value);
        }
    }
}
