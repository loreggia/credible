using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

/// <summary>
/// Lists the versions of a secret's value for an environment, newest first, without the values.
/// </summary>
public static class SecretVersionList
{
    public sealed class Handler : IRequestHandler<SecretVersionListRequest, ListResponse<SecretVersionListItem>>
    {
        private readonly SecretExpiries _expiries;
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly ISecretValueResolver _resolver;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IPermissionService permissionService,
            ISecretValueResolver resolver,
            RequestValidator validator,
            SecretExpiries expiries
        )
        {
            _expiries = expiries;
            _dbContext = dbContext;
            _permissionService = permissionService;
            _resolver = resolver;
            _validator = validator;
        }

        public async Task<ListResponse<SecretVersionListItem>> HandleAsync(
            SecretVersionListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext
                .Secrets.Where(s => s.Uid == request.SecretUid)
                .Select(s => new { s.Id, FolderUid = s.Folder.Uid })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw ApiException.NotFound("The secret does not exist.");

            var access = await _permissionService.GetFolderAccessAsync(secret.FolderUid, cancellationToken);
            access.Require(PermissionLevel.Read);

            var environment = await _resolver.FindEnvironmentAsync(request.Environment, cancellationToken);
            access.Require(PermissionLevel.Read, environment?.Uid, environment?.Name);
            var source = await SecretVersions.SourceAsync(_dbContext, secret.Id, environment, cancellationToken);

            var current = await _dbContext
                .SecretValues.Where(v => v.SecretId == secret.Id && v.EnvironmentId == source)
                .Select(v => (int?)v.Version)
                .FirstOrDefaultAsync(cancellationToken);

            var versions = _dbContext.SecretValueVersions.Where(v =>
                v.SecretId == secret.Id && v.EnvironmentId == source
            );
            var totalCount = await versions.CountAsync(cancellationToken);

            // the files' content isn't loaded, only its size
            var items = await versions
                .OrderByDescending(v => v.Version)
                .Paged(request)
                .Select(v => new
                {
                    v.Version,
                    v.Created,
                    v.Creator,
                    v.FileName,
                    v.ContentType,
                    v.RevokedAt,
                    v.RevokedBy,
                    v.RevocationReason,
                    v.ExpiresAt,
                    Size = v.Content == null ? 0 : v.Content.Length,
                })
                .ToListAsync(cancellationToken);

            return new ListResponse<SecretVersionListItem>(
                totalCount,
                items
                    .Select(v => new SecretVersionListItem(
                        v.Version,
                        v.Created,
                        v.Creator,
                        v.Version == current,
                        v.FileName == null
                            ? null
                            : new SecretFileInfo(v.FileName, v.ContentType ?? "application/octet-stream", v.Size)
                    )
                    {
                        Revocation = SecretRevocations.Of(v.RevokedAt, v.RevokedBy, v.RevocationReason),
                        Expiry = _expiries.Of(v.ExpiresAt),
                    })
                    .ToList()
            );
        }
    }

    public sealed class RequestValidator : AbstractValidator<SecretVersionListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
            RuleFor(x => x.SecretUid).NotEqual(Guid.Empty);
        }
    }
}
