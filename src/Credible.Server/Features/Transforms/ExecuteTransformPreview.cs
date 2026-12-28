using Credible.Server.DataAccess;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Credible.Server.Resources;
using Credible.Server.Services;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

/// <summary>
/// Runs steps that aren't saved yet. It reads nothing but the secrets the placeholders name, with the caller's
/// permissions, so it needs no permission of its own.
/// </summary>
public static class ExecuteTransformPreview
{
    public sealed class Handler : IRequestHandler<ExecuteTransformPreviewRequest, ExecuteTransformPreviewResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ITransformFactory _factory;
        private readonly IFolderService _folderService;
        private readonly GetSecretValue.Handler _getSecretValue;
        private readonly ILogger<Handler> _logger;
        private readonly ITransformProcessor _processor;

        public Handler(
            ApplicationDbContext dbContext,
            ITransformFactory factory,
            ITransformProcessor processor,
            IFolderService folderService,
            GetSecretValue.Handler getSecretValue,
            ILogger<Handler> logger
        )
        {
            _dbContext = dbContext;
            _factory = factory;
            _processor = processor;
            _folderService = folderService;
            _getSecretValue = getSecretValue;
            _logger = logger;
        }

        public async Task<ExecuteTransformPreviewResponse> HandleAsync(
            ExecuteTransformPreviewRequest request,
            CancellationToken cancellationToken = default
        )
        {
            var input = request.Input;
            var options = request.Steps.Select(s => new Dictionary<string, string?>(s.Options)).ToList();

            if (request.ReplaceSecrets)
            {
                var folder = request.FolderUid is { } folderUid
                    ? await _folderService.GetFolderTreeAsync(folderUid, cancellationToken)
                    : null;
                string? environment = null;
                if (request.EnvironmentUid is { } environmentUid)
                {
                    environment = await _dbContext
                        .Environments.Where(e => e.Uid == environmentUid)
                        .Select(e => e.Name)
                        .FirstOrDefaultAsync(cancellationToken)
                        ?? throw ApiException.NotFound(EnvironmentsTexts.NotFound);
                }

                var placeholders = new SecretPlaceholders(_getSecretValue, environment, folder?.GetPath());
                try
                {
                    input = await placeholders.ReplaceAsync(input, cancellationToken);
                    await placeholders.ReplaceInOptionsAsync(options, cancellationToken);
                }
                catch (SecretPlaceholderException ex)
                {
                    return new ExecuteTransformPreviewResponse(false, ex.Message);
                }
            }

            var transform = _factory.Create(
                null,
                null,
                request.Steps.Zip(options, (s, o) => new TransformStepDefinition(null, null, s.Type, o))
            );

            try
            {
                var output = await _processor.ExecuteAsync(transform, input, cancellationToken);
                return new ExecuteTransformPreviewResponse(true, output);
            }
            catch (Exception ex)
            {
                _logger.LogInformation(ex, "Error during transform execution.");
                return new ExecuteTransformPreviewResponse(false, ex.Message);
            }
        }
    }
}
