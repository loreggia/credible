using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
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
        private readonly ITransformFactory _factory;
        private readonly GetSecretValue.Handler _getSecretValue;
        private readonly ILogger<Handler> _logger;
        private readonly ITransformProcessor _processor;

        public Handler(
            IPermissionService permissionService,
            ApplicationDbContext dbContext,
            ITransformFactory factory,
            ITransformProcessor processor,
            GetSecretValue.Handler getSecretValue,
            ILogger<Handler> logger
        )
        {
            _permissionService = permissionService;
            _dbContext = dbContext;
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
            if (!_permissionService.IsClient)
            {
                await _permissionService.RequireAreaPermissionAsync(
                    PermissionArea.Transforms,
                    PermissionLevel.Read,
                    cancellationToken
                );
            }

            var uid = Guid.TryParse(request.UidOrName, out var parsed) ? parsed : (Guid?)null;

            TransformEntity? entity;

            if (uid == null)
            {
                entity = await _dbContext
                    .Transforms.Include(t => t.Steps)
                    .FirstOrDefaultAsync(t => t.Name == request.UidOrName, cancellationToken);
            }
            else
            {
                entity = await _dbContext
                    .Transforms.Include(t => t.Steps)
                    .FirstOrDefaultAsync(t => t.Uid == uid, cancellationToken);
            }

            if (entity == null)
            {
                throw ApiException.NotFound($"The transform {request.UidOrName} does not exist.");
            }

            var input = request.Input;
            var steps = entity
                .Steps.OrderBy(s => s.Order)
                .ThenBy(s => s.Id)
                .Select(s => (s.Type, Options: Shared.DeserializeOptions(s.Options)))
                .ToList();

            if (!request.KeepVariables)
            {
                // placeholders can be in the input or in the step values; the latter are replaced before the
                // steps run so that the handlers escape the secret values (e.g. JSON strings)
                var placeholders = new SecretPlaceholders(_getSecretValue, request.Environment);
                try
                {
                    input = await placeholders.ReplaceAsync(input, cancellationToken);
                    foreach (var options in steps.Select(s => s.Options).OfType<Dictionary<string, string?>>())
                    {
                        foreach (var (key, value) in options.Where(o => o.Value != null).ToList())
                        {
                            options[key] = await placeholders.ReplaceAsync(value!, cancellationToken);
                        }
                    }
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
                return new ExecuteTransformResponse(true, output);
            }
            catch (Exception ex)
            {
                _logger.LogInformation(ex, "Error during transform execution.");
                return new ExecuteTransformResponse(false, ex.Message);
            }
        }
    }
}
