using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Makes a version of a secret's value the current value again. It's copied as a new version, so the versions in
/// between are kept.
/// </summary>
public static class RestoreSecretVersion
{
    public sealed class Handler : IRequestHandler<RestoreSecretVersionRequest, RestoreSecretVersionResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly ISecretValueResolver _resolver;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IPermissionService permissionService,
            ISecretValueResolver resolver,
            RequestValidator validator
        )
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _resolver = resolver;
            _validator = validator;
        }

        public async Task<RestoreSecretVersionResponse> HandleAsync(
            RestoreSecretVersionRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext
                .Secrets.Include(s => s.Values)
                .Include(s => s.Folder)
                .FirstOrDefaultAsync(s => s.Uid == request.SecretUid, cancellationToken)
                ?? throw ApiException.NotFound(SecretsTexts.NotFound);

            var access = await _permissionService.GetFolderAccessAsync(secret.Folder.Uid, cancellationToken);
            access.Require(PermissionLevel.Read);

            var environment = await _resolver.FindEnvironmentAsync(request.Environment, cancellationToken);
            access.Require(PermissionLevel.Read, environment?.Uid, environment?.Name);
            var version = await SecretVersions.FindAsync(
                _dbContext,
                secret.Id,
                secret.Name,
                environment,
                request.Version,
                cancellationToken
            );

            // the version is the environment's, or the default's if the environment has no override
            if (version.EnvironmentId == null)
            {
                access.Require(PermissionLevel.Write);
            }
            else
            {
                access.Require(PermissionLevel.Write, environment?.Uid, environment?.Name);
            }

            if (version.RevokedAt != null)
            {
                throw ApiException.BadRequest(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.RestoreRevoked, version.Version)
                );
            }

            await SecretValues.RestoreAsync(_dbContext, secret, version, cancellationToken);
            await _dbContext.SaveChangesAsync(CancellationToken.None);

            var restored = secret.Values.First(v => v.EnvironmentId == version.EnvironmentId);
            return new RestoreSecretVersionResponse(restored.Version);
        }
    }

    public sealed class RequestValidator : AbstractValidator<RestoreSecretVersionRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.SecretUid).NotEqual(Guid.Empty);
            RuleFor(x => x.Version).GreaterThan(0);
        }
    }
}
