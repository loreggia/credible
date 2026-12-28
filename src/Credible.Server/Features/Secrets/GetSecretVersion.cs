using System.Globalization;
using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Server.Encryption;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Reads a version of a secret's value. It's recorded in the audit log with the version's number. A file secret's
/// file is downloaded from <c>Secrets/File/{uid}?version=</c>.
/// </summary>
public static class GetSecretVersion
{
    public sealed class Handler : IRequestHandler<GetSecretVersionRequest, GetSecretValueResponse>
    {
        private readonly SecretExpiries _expiries;
        private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
        private readonly ApplicationDbContext _dbContext;
        private readonly ISecretProtector _protector;
        private readonly IPermissionService _permissionService;
        private readonly ISecretValueResolver _resolver;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            ISecretProtector protector,
            IPermissionService permissionService,
            ISecretValueResolver resolver,
            IClaimsPrincipalAccessor claimsPrincipalAccessor,
            RequestValidator validator,
            SecretExpiries expiries
        )
        {
            _expiries = expiries;
            _dbContext = dbContext;
            _protector = protector;
            _permissionService = permissionService;
            _resolver = resolver;
            _claimsPrincipalAccessor = claimsPrincipalAccessor;
            _validator = validator;
        }

        public async Task<GetSecretValueResponse> HandleAsync(
            GetSecretVersionRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext
                .Secrets.Where(s => s.Uid == request.SecretUid)
                .Select(s => new
                {
                    s.Id,
                    s.Uid,
                    s.Name,
                    s.Kind,
                    FolderUid = s.Folder.Uid,
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw ApiException.NotFound(SecretsTexts.NotFound);

            var access = await _permissionService.GetFolderAccessAsync(secret.FolderUid, cancellationToken);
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

            if (version.RevokedAt != null)
            {
                throw ApiException.Gone(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.VersionRevoked, version.Version, secret.Name)
                );
            }

            if (_expiries.IsBlocked(version.ExpiresAt))
            {
                throw ApiException.Gone(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.VersionExpired, version.Version, secret.Name)
                );
            }

            await SecretVersions.AuditReadAsync(_dbContext, _claimsPrincipalAccessor, version, cancellationToken);

            return new GetSecretValueResponse(
                secret.Uid,
                secret.Name,
                await _protector.UnprotectTextAsync(
                    version.KeyId,
                    version.Value,
                    ProtectionPurposes.SecretValue(secret.Uid, version.Environment?.Uid),
                    cancellationToken
                ),
                version.EnvironmentId == null ? SecretValueSource.Default : SecretValueSource.Override,
                secret.Kind,
                version.FileName == null
                    ? null
                    : new SecretFileInfo(
                        version.FileName,
                        version.ContentType ?? "application/octet-stream",
                        version.Size ?? 0
                    )
            )
            {
                Version = version.Version,
                Expiry = _expiries.Of(version.ExpiresAt),
            };
        }
    }

    public sealed class RequestValidator : AbstractValidator<GetSecretVersionRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.SecretUid).NotEqual(Guid.Empty);
            RuleFor(x => x.Version).GreaterThan(0);
        }
    }
}
