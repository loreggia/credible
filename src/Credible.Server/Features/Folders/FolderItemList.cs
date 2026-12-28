using Credible.Server.DataAccess;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Folders;

/// <summary>
/// Lists the secrets and transforms of a folder together, ordered by name.
/// </summary>
public static class FolderItemList
{
    public sealed class Handler : IRequestHandler<FolderItemListRequest, ListResponse<FolderItem>>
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

        public async Task<ListResponse<FolderItem>> HandleAsync(
            FolderItemListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            await _permissionService.RequireFolderPermissionAsync(
                request.FolderUid,
                PermissionLevel.Read,
                cancellationToken
            );

            var folder = await _dbContext.Folders.FirstOrDefaultAsync(
                f => f.Uid == request.FolderUid,
                cancellationToken
            ) ?? throw ApiException.NotFound();

            long? environmentId = null;
            if (request.EnvironmentUid is { } environmentUid)
            {
                environmentId = await _dbContext
                    .Environments.Where(e => e.Uid == environmentUid)
                    .Select(e => (long?)e.Id)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw ApiException.NotFound(EnvironmentsTexts.NotFound);
            }

            // the names of both kinds are paged together, then the details of the secrets on the page are loaded
            var secretQuery = _dbContext.Secrets.Where(s => s.FolderId == folder.Id);
            if (request.ExpiringOnly)
            {
                // expiries are stored in UTC, so SQLite compares them in order too
                var limit = _expiries.WarningLimit;
                secretQuery = secretQuery.Where(s =>
                    s.Values.Where(v => v.EnvironmentId == environmentId || v.EnvironmentId == null)
                        .OrderBy(v => v.EnvironmentId == null ? 1 : 0)
                        .Select(v => v.ExpiresAt)
                        .FirstOrDefault() <= limit
                );
            }

            var secrets = await secretQuery
                .Filtered(request, filter => s => s.Name.ToLower().Contains(filter))
                .Select(s => new
                {
                    s.Id,
                    s.Uid,
                    s.Name,
                    s.Kind,
                })
                .ToListAsync(cancellationToken);
            var transforms = await _dbContext
                .Transforms.Where(t => t.FolderId == folder.Id && !request.ExpiringOnly)
                .Filtered(request, filter => t => t.Name.ToLower().Contains(filter))
                .Select(t => new { t.Uid, t.Name })
                .ToListAsync(cancellationToken);

            var page = secrets
                .Select(s => (s.Uid, s.Name, SecretId: (long?)s.Id, s.Kind))
                .Concat(transforms.Select(t => (t.Uid, t.Name, SecretId: (long?)null, Kind: SecretKind.Value)))
                .OrderBy(i => i.Name, StringComparer.InvariantCultureIgnoreCase)
                .ThenBy(i => i.SecretId == null)
                .Paged(request)
                .ToList();

            var secretIds = page.Where(i => i.SecretId != null).Select(i => i.SecretId!.Value).ToList();
            var details = await _dbContext
                .Secrets.Where(s => secretIds.Contains(s.Id))
                .Select(s => new
                {
                    s.Id,
                    Source = environmentId != null && s.Values.Any(v => v.EnvironmentId == environmentId)
                        ? SecretValueSource.Override
                    : s.Values.Any(v => v.EnvironmentId == null) ? SecretValueSource.Default
                    : SecretValueSource.None,
                    // the file the environment resolves to: its override's, else the default's
                    File = s.Kind == SecretKind.File
                        ? s
                            .Values.Where(v =>
                                v.Content != null && (v.EnvironmentId == environmentId || v.EnvironmentId == null)
                            )
                            .OrderBy(v => v.EnvironmentId == null ? 1 : 0)
                            .Select(v => new SecretFileInfo(
                                v.FileName ?? "file",
                                v.ContentType ?? "application/octet-stream",
                                v.Size ?? 0
                            ))
                            .FirstOrDefault()
                        : null,
                    // the override's version if the environment has one, else the default's
                    Version = s
                        .Values.Where(v => v.EnvironmentId == environmentId || v.EnvironmentId == null)
                        .OrderBy(v => v.EnvironmentId == null ? 1 : 0)
                        .Select(v => (int?)v.Version)
                        .FirstOrDefault(),
                    IsRevoked = s
                        .Values.Where(v => v.EnvironmentId == environmentId || v.EnvironmentId == null)
                        .OrderBy(v => v.EnvironmentId == null ? 1 : 0)
                        .Select(v => v.RevokedAt != null)
                        .FirstOrDefault(),
                    ExpiresAt = s
                        .Values.Where(v => v.EnvironmentId == environmentId || v.EnvironmentId == null)
                        .OrderBy(v => v.EnvironmentId == null ? 1 : 0)
                        .Select(v => v.ExpiresAt)
                        .FirstOrDefault(),
                })
                .ToDictionaryAsync(s => s.Id, cancellationToken);

            // the values that expire of the other environments, of which the soonest is picked below (SQLite can't
            // order by DateTimeOffset); the default is one of them only when the environment has an override
            var otherExpiries = (
                await _dbContext
                    .SecretValues.Where(v =>
                        secretIds.Contains(v.SecretId)
                        && v.ExpiresAt != null
                        && v.RevokedAt == null
                        && v.EnvironmentId != environmentId
                    )
                    .Select(v => new
                    {
                        v.SecretId,
                        IsDefault = v.EnvironmentId == null,
                        EnvironmentName = (string?)v.Environment!.Name,
                        ExpiresAt = v.ExpiresAt!.Value,
                    })
                    .ToListAsync(cancellationToken)
            )
                .Where(v => !v.IsDefault || details[v.SecretId].Source == SecretValueSource.Override)
                .GroupBy(v => v.SecretId)
                .ToDictionary(
                    g => g.Key,
                    g =>
                    {
                        var soonest = g.MinBy(v => v.ExpiresAt)!;
                        return new EnvironmentExpiry(soonest.EnvironmentName, _expiries.Of(soonest.ExpiresAt)!);
                    }
                );

            var items = page.Select(i =>
                    i.SecretId is { } id
                        ? new FolderItem(
                            i.Uid,
                            i.Name,
                            i.Kind == SecretKind.File ? FolderItemType.File : FolderItemType.Value,
                            details[id].Source,
                            details[id].File,
                            details[id].Version,
                            details[id].IsRevoked,
                            _expiries.Of(details[id].ExpiresAt),
                            otherExpiries.GetValueOrDefault(id)
                        )
                        : new FolderItem(i.Uid, i.Name, FolderItemType.Transform)
                )
                .ToList();

            return new ListResponse<FolderItem>(secrets.Count + transforms.Count, items);
        }
    }

    public sealed class RequestValidator : AbstractValidator<FolderItemListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
            RuleFor(x => x.FolderUid).NotEqual(Guid.Empty);
        }
    }
}
