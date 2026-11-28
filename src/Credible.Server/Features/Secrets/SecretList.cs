using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Secrets;

public static class SecretList
{
    public sealed class Handler : IRequestHandler<SecretListRequest, ListResponse<SecretListItem>>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IPermissionService _permissionService;
        private readonly RequestValidator _validator;

        public Handler(ApplicationDbContext dbContext, IPermissionService permissionService, RequestValidator validator)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _validator = validator;
        }

        public async Task<ListResponse<SecretListItem>> HandleAsync(
            SecretListRequest request,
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

            var query = _dbContext
                .Secrets.Where(s => s.FolderId == folder.Id)
                .Filtered(request, filter => s => s.Name.ToLower().Contains(filter));

            var totalCount = await query.CountAsync(cancellationToken);

            long? environmentId = null;
            if (request.EnvironmentUid is { } environmentUid)
            {
                environmentId = await _dbContext
                    .Environments.Where(e => e.Uid == environmentUid)
                    .Select(e => (long?)e.Id)
                    .FirstOrDefaultAsync(cancellationToken)
                    ?? throw ApiException.NotFound("The environment does not exist.");
            }

            var result = await query
                .OrderBy(s => s.Name)
                .Paged(request)
                .Select(s => new SecretListItem(
                    s.Uid,
                    s.Name,
                    environmentId != null && s.Values.Any(v => v.EnvironmentId == environmentId)
                            ? SecretValueSource.Override
                        : s.Values.Any(v => v.EnvironmentId == null) ? SecretValueSource.Default
                        : SecretValueSource.None,
                    s.Kind,
                    // the file the environment resolves to: its override's, else the default's
                    s.Kind == SecretKind.File
                        ? s
                            .Values.Where(v =>
                                v.Content != null && (v.EnvironmentId == environmentId || v.EnvironmentId == null)
                            )
                            .OrderBy(v => v.EnvironmentId == null ? 1 : 0)
                            .Select(v => new SecretFileInfo(
                                v.FileName ?? "file",
                                v.ContentType ?? "application/octet-stream",
                                v.Content!.Length
                            ))
                            .FirstOrDefault()
                        : null
                ))
                .ToArrayAsync(cancellationToken);

            return new ListResponse<SecretListItem>(totalCount, result);
        }
    }

    public sealed class RequestValidator : AbstractValidator<SecretListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
