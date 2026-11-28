using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class GetSecretValue
{
    public sealed class Handler : IRequestHandler<GetSecretValueRequest, GetSecretValueResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;
        private readonly ISecretValueResolver _resolver;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService,
            ISecretValueResolver resolver
        )
        {
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
            _resolver = resolver;
        }

        public async Task<GetSecretValueResponse> HandleAsync(
            GetSecretValueRequest request,
            CancellationToken cancellationToken = default
        )
        {
            var pathElements = request.Path.Split('/');
            var folderNames = pathElements[..^1];
            var secretName = pathElements[^1];

            var folder = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken)
                ?? throw ApiException.NotFound();

            foreach (var folderName in folderNames)
            {
                folder = folder.Children.FirstOrDefault(f =>
                    string.Equals(f.Name, folderName, StringComparison.InvariantCultureIgnoreCase)
                ) ?? throw ApiException.NotFound($"The folder {folder.Name}/{folderName} does not exist.");
            }

            await _permissionService.RequireFolderPermissionAsync(folder.Uid, PermissionLevel.Read, cancellationToken);

            var secret = await _dbContext.Secrets.FirstOrDefaultAsync(
                s => s.FolderId == folder.Id && s.Name.ToLower() == secretName.ToLower(),
                cancellationToken
            ) ?? throw ApiException.NotFound($"The secret {folder.Name}/{secretName} does not exist.");

            var environment = await _resolver.FindEnvironmentAsync(request.Environment, cancellationToken);

            var resolved = await _resolver.ResolveAsync(secret.Id, environment?.Id, cancellationToken);
            if (resolved.Source == SecretValueSource.None)
            {
                throw ApiException.NotFound(
                    environment == null
                        ? $"The secret {folder.Name}/{secretName} has no value."
                        : $"The secret {folder.Name}/{secretName} has no value for {environment.Name}."
                );
            }

            // a file secret's file is downloaded separately, from Secrets/File/{uid}
            return new GetSecretValueResponse(
                secret.Uid,
                secret.Name,
                resolved.Value,
                resolved.Source,
                secret.Kind,
                resolved.File
            );
        }
    }
}
