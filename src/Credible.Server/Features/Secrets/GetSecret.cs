using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class GetSecret
{
    public sealed class Handler : IRequestHandler<GetSecretRequest, GetSecretResponse>
    {
        private readonly SecretExpiries _expiries;
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(
            ApplicationDbContext dbContext,
            IPermissionService permissionService,
            RequestValidator validator,
            SecretExpiries expiries
        )
        {
            _expiries = expiries;
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task<GetSecretResponse> HandleAsync(
            GetSecretRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var secret = await _dbContext
                .Secrets.Select(s => new
                {
                    s.Uid,
                    s.Name,
                    s.Kind,
                    FolderUid = s.Folder.Uid,
                    // the files' content isn't loaded, only its size
                    Values = s
                        .Values.OrderBy(v => v.Environment == null ? -1 : v.Environment.SortOrder)
                        .ThenBy(v => v.Environment!.NormalizedName)
                        .Select(v => new
                        {
                            EnvironmentUid = v.Environment == null ? (Guid?)null : v.Environment.Uid,
                            EnvironmentName = v.Environment!.Name,
                            v.Value,
                            v.FileName,
                            v.ContentType,
                            v.Version,
                            v.RevokedAt,
                            v.RevokedBy,
                            v.RevocationReason,
                            v.ExpiresAt,
                            Size = v.Content == null ? 0 : v.Content.Length,
                        })
                        .ToList(),
                })
                .SingleOrDefaultAsync(s => s.Uid == request.Uid, cancellationToken)
                ?? throw ApiException.NotFound("The secret does not exist.");

            var access = await _permissionService.GetFolderAccessAsync(secret.FolderUid, cancellationToken);
            access.Require(PermissionLevel.Read);

            SecretFileInfo? FileOf(string? fileName, string? contentType, long size) =>
                fileName == null ? null : new SecretFileInfo(fileName, contentType ?? "application/octet-stream", size);

            var defaultValue = secret.Values.FirstOrDefault(v => v.EnvironmentUid == null);
            return new GetSecretResponse(
                secret.Uid,
                secret.FolderUid,
                secret.Name,
                secret.Kind,
                defaultValue?.Value,
                defaultValue == null
                    ? null
                    : FileOf(defaultValue.FileName, defaultValue.ContentType, defaultValue.Size),
                secret
                    // only the overrides of environments whose values the caller can read
                    .Values.Where(v => v.EnvironmentUid != null && access.CanRead(v.EnvironmentUid))
                    .Select(v => new SecretEnvironmentValue(
                        v.EnvironmentUid!.Value,
                        v.EnvironmentName,
                        v.Value,
                        FileOf(v.FileName, v.ContentType, v.Size)
                    )
                    {
                        Version = v.Version,
                        Revocation = SecretRevocations.Of(v.RevokedAt, v.RevokedBy, v.RevocationReason),
                        Expiry = _expiries.Of(v.ExpiresAt),
                    })
                    .ToList()
            )
            {
                Version = defaultValue?.Version,
                Revocation =
                    defaultValue == null
                        ? null
                        : SecretRevocations.Of(
                            defaultValue.RevokedAt,
                            defaultValue.RevokedBy,
                            defaultValue.RevocationReason
                        ),
                Expiry = _expiries.Of(defaultValue?.ExpiresAt),
            };
        }
    }

    public sealed class RequestValidator : AbstractValidator<GetSecretRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Uid).NotEqual(Guid.Empty);
        }
    }
}
