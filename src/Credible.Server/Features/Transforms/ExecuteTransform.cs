using System.Globalization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class ExecuteTransform
{
    public sealed class Handler : IRequestHandler<ExecuteTransformRequest, ExecuteTransformResponse>
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _dbContext;
        private readonly IFolderService _folderService;
        private readonly ITransformFactory _factory;
        private readonly GetSecretValue.Handler _getSecretValue;
        private readonly ILogger<Handler> _logger;
        private readonly ITransformProcessor _processor;

        public Handler(
            IPermissionService permissionService,
            ApplicationDbContext dbContext,
            IFolderService folderService,
            ITransformFactory factory,
            ITransformProcessor processor,
            GetSecretValue.Handler getSecretValue,
            ILogger<Handler> logger
        )
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
            _folderService = folderService;
            _factory = factory;
            _getSecretValue = getSecretValue;
            _processor = processor;
            _logger = logger;
        }

        public async Task<ExecuteTransformResponse> HandleAsync(
            ExecuteTransformRequest request,
            CancellationToken cancellationToken = default
        )
        {
            var entity = await FindAsync(request.UidOrName, cancellationToken);
            var folder = await _folderService.GetFolderTreeAsync(entity.Folder.Uid, cancellationToken);

            await _permissionService.RequireFolderPermissionAsync(
                entity.Folder.Uid,
                PermissionLevel.Read,
                cancellationToken
            );

            var input = request.Input;
            var steps = entity
                .Steps.OrderBy(s => s.Order)
                .ThenBy(s => s.Id)
                .Select(s => (s.Type, Options: Shared.DeserializeOptions(s.Options)))
                .ToList();

            IReadOnlyList<string> warnings = [];
            if (!request.KeepVariables)
            {
                // placeholders can be in the input or in the step values
                var placeholders = new SecretPlaceholders(
                    _getSecretValue,
                    request.Environment,
                    folder?.GetPath(),
                    request.SkipRevoked,
                    request.FailOnExpired
                );
                try
                {
                    input = await placeholders.ReplaceAsync(input, cancellationToken);
                    await placeholders.ReplaceInOptionsAsync(steps.Select(s => s.Options), cancellationToken);
                    warnings = placeholders.Warnings;
                }
                catch (SecretPlaceholderException ex)
                {
                    return new ExecuteTransformResponse(false, ex.Message);
                }
            }

            var transform = _factory.Create(
                entity.Uid,
                entity.Name,
                steps.Select(s => new TransformStepDefinition(null, null, s.Type, s.Options))
            );

            try
            {
                var output = await _processor.ExecuteAsync(transform, input, cancellationToken);
                return new ExecuteTransformResponse(true, output) { Warnings = warnings };
            }
            catch (Exception ex)
            {
                _logger.LogInformation(ex, "Error during transform execution.");
                return new ExecuteTransformResponse(false, ex.Message);
            }
        }

        /// <summary>
        /// Finds a transform by its uid or its path. A name without a folder, as used before transforms were stored
        /// in folders, finds the only transform with that name in the folders the caller may read.
        /// </summary>
        private async Task<TransformEntity> FindAsync(string uidOrPath, CancellationToken cancellationToken)
        {
            var transforms = _dbContext.Transforms.Include(t => t.Steps).Include(t => t.Folder);

            if (Guid.TryParse(uidOrPath, out var uid))
            {
                return await transforms.FirstOrDefaultAsync(t => t.Uid == uid, cancellationToken)
                    ?? throw ApiException.NotFound(
                        string.Format(CultureInfo.CurrentCulture, TransformsTexts.NamedNotFound, uidOrPath)
                    );
            }

            var path = uidOrPath.Trim('/');
            var separator = path.LastIndexOf('/');
            var name = path[(separator + 1)..].ToLowerInvariant();

            if (separator >= 0)
            {
                var root = await _folderService.GetFolderTreeAsync(Guid.Empty, cancellationToken);
                var folder = root?.FindByPath(path[..separator].Split('/'))
                    ?? throw ApiException.NotFound(
                        string.Format(CultureInfo.CurrentCulture, TransformsTexts.NamedNotFound, path)
                    );

                return await transforms.FirstOrDefaultAsync(
                    t => t.FolderId == folder.Id && t.Name.ToLower() == name,
                    cancellationToken
                )
                    ?? throw ApiException.NotFound(
                        string.Format(CultureInfo.CurrentCulture, TransformsTexts.NamedNotFound, path)
                    );
            }

            var candidates = await transforms.Where(t => t.Name.ToLower() == name).ToListAsync(cancellationToken);
            var readable = new List<TransformEntity>();
            foreach (var candidate in candidates)
            {
                var level = await _permissionService.GetFolderPermissionAsync(candidate.Folder.Uid, cancellationToken);
                if (level >= PermissionLevel.Read)
                {
                    readable.Add(candidate);
                }
            }

            return readable.Count switch
            {
                1 => readable[0],
                0 => throw ApiException.NotFound(
                    string.Format(CultureInfo.CurrentCulture, TransformsTexts.NamedNotFound, path)
                ),
                _ => throw ApiException.BadRequest(
                    string.Format(CultureInfo.CurrentCulture, TransformsTexts.Ambiguous, path)
                ),
            };
        }
    }
}
