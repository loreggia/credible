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
        private readonly SecretExpiries _expiries;
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly IPermissionService _permissionService;
        private readonly GetSecretVersion.Handler _getVersion;
        private readonly ISecretValueResolver _resolver;

        public Handler(
            ApplicationDbContext dbContext,
            IFolderService folderService,
            IPermissionService permissionService,
            ISecretValueResolver resolver,
            GetSecretVersion.Handler getVersion,
            SecretExpiries expiries
        )
        {
            _expiries = expiries;
            _dbContext = dbContext;
            _folderService = folderService;
            _permissionService = permissionService;
            _resolver = resolver;
            _getVersion = getVersion;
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

            var access = await _permissionService.GetFolderAccessAsync(folder.Uid, cancellationToken);
            access.Require(PermissionLevel.Read);

            var lower = secretName.ToLowerInvariant();
            var secret = await _dbContext.Secrets.FirstOrDefaultAsync(
                s => s.FolderId == folder.Id && s.Name.ToLower() == lower,
                cancellationToken
            ) ?? throw ApiException.NotFound($"The secret {folder.Name}/{secretName} does not exist.");

            if (request.Version is { } version)
            {
                return await _getVersion.HandleAsync(
                    new GetSecretVersionRequest(secret.Uid, version, request.Environment),
                    cancellationToken
                );
            }

            var environment = await _resolver.FindEnvironmentAsync(request.Environment, cancellationToken);
            // refused rather than falling back to the default value, so a pipeline doesn't get the wrong one
            access.Require(PermissionLevel.Read, environment?.Uid, environment?.Name);

            var resolved = await _resolver.ResolveAsync(secret.Id, environment?.Id, cancellationToken);
            if (resolved.Source == SecretValueSource.None)
            {
                throw ApiException.NotFound(
                    environment == null
                        ? $"The secret {folder.Name}/{secretName} has no value."
                        : $"The secret {folder.Name}/{secretName} has no value for {environment.Name}."
                );
            }

            if (resolved.Revocation != null)
            {
                throw ApiException.Gone(
                    environment == null || resolved.Source == SecretValueSource.Default
                        ? $"{request.Path} is revoked."
                        : $"{request.Path} is revoked for {environment.Name}."
                );
            }

            if (_expiries.IsBlocked(resolved.ExpiresAt))
            {
                throw ApiException.Gone(
                    SecretExpiries.ExpiredMessage(
                        request.Path,
                        resolved.Source == SecretValueSource.Override ? environment?.Name : null,
                        resolved.ExpiresAt!.Value
                    )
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
            )
            {
                Version = resolved.Version,
                Expiry = _expiries.Of(resolved.ExpiresAt),
            };
        }
    }
}
