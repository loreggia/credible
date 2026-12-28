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
/// Downloads the file of a file secret for an environment: the environment's file if it has one, else the default. A
/// version of the file can be downloaded too, which is recorded in the audit log.
/// </summary>
public static class GetSecretFile
{
    public sealed class Handler : IRequestHandler<GetSecretFileRequest, GetSecretFileResponse>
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
            _claimsPrincipalAccessor = claimsPrincipalAccessor;
            _dbContext = dbContext;
            _protector = protector;
            _permissionService = permissionService;
            _resolver = resolver;
            _validator = validator;
        }

        public async Task<GetSecretFileResponse> HandleAsync(
            GetSecretFileRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext
                .Secrets.Where(s => s.Uid == request.Uid)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Kind,
                    FolderUid = s.Folder.Uid,
                })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw ApiException.NotFound(SecretsTexts.NotFound);

            var access = await _permissionService.GetFolderAccessAsync(secret.FolderUid, cancellationToken);
            access.Require(PermissionLevel.Read);

            if (secret.Kind != SecretKind.File)
            {
                throw ApiException.BadRequest(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.NotAFile, secret.Name)
                );
            }

            var environment = await _resolver.FindEnvironmentAsync(request.Environment, cancellationToken);
            access.Require(PermissionLevel.Read, environment?.Uid, environment?.Name);

            if (request.Version is { } number)
            {
                var version = await SecretVersions.FindAsync(
                    _dbContext,
                    secret.Id,
                    secret.Name,
                    environment,
                    number,
                    cancellationToken
                );
                if (version.RevokedAt != null)
                {
                    throw ApiException.Gone(
                        string.Format(
                            CultureInfo.CurrentCulture,
                            SecretsTexts.VersionRevoked,
                            version.Version,
                            secret.Name
                        )
                    );
                }

                if (_expiries.IsBlocked(version.ExpiresAt))
                {
                    throw ApiException.Gone(
                        string.Format(
                            CultureInfo.CurrentCulture,
                            SecretsTexts.VersionExpired,
                            version.Version,
                            secret.Name
                        )
                    );
                }

                await SecretVersions.AuditReadAsync(_dbContext, _claimsPrincipalAccessor, version, cancellationToken);

                return new GetSecretFileResponse(
                    version.FileName ?? "file",
                    version.ContentType ?? "application/octet-stream",
                    await _protector.UnprotectNullableAsync(
                        version.KeyId,
                        version.Content,
                        ProtectionPurposes.SecretFile(request.Uid, version.Environment?.Uid),
                        cancellationToken
                    ) ?? []
                );
            }

            var file = await _resolver.ResolveFileAsync(secret.Id, environment?.Id, cancellationToken)
                ?? throw ApiException.NotFound(
                    environment == null
                        ? string.Format(CultureInfo.CurrentCulture, SecretsTexts.NoFile, secret.Name)
                        : string.Format(
                            CultureInfo.CurrentCulture,
                            SecretsTexts.NoFileFor,
                            secret.Name,
                            environment.Name
                        )
                );

            if (file.IsRevoked)
            {
                throw ApiException.Gone(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.FileRevoked, secret.Name)
                );
            }

            if (_expiries.IsBlocked(file.ExpiresAt))
            {
                throw ApiException.Gone(
                    string.Format(CultureInfo.CurrentCulture, SecretsTexts.FileExpired, secret.Name)
                );
            }

            return new GetSecretFileResponse(file.FileName, file.ContentType, file.Content);
        }
    }

    public sealed class RequestValidator : AbstractValidator<GetSecretFileRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
            RuleFor(x => x.Version).GreaterThan(0);
        }
    }
}
