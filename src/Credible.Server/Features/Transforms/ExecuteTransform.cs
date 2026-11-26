using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Features.Transforms;

public static class ExecuteTransform
{
    public sealed class Handler : IRequestHandler<ExecuteTransformRequest, ExecuteTransformResponse>
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ITransformFactory _factory;
        private readonly ILogger<Handler> _logger;
        private readonly ITransformProcessor _processor;

        public Handler(
            ApplicationDbContext dbContext,
            ITransformFactory factory,
            ITransformProcessor processor,
            ILogger<Handler> logger
        )
        {
            _dbContext = dbContext;
            _factory = factory;
            _processor = processor;
            _logger = logger;
        }

        public async Task<ExecuteTransformResponse> HandleAsync(
            ExecuteTransformRequest request,
            CancellationToken cancellationToken = default
        )
        {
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

            var transform = _factory.Create(
                entity.Uid,
                entity.Name,
                entity.Steps.Select(s =>
                {
                    var options = Shared.DeserializeOptions(s.Options);
                    return new TransformStepDefinition(null, null, s.Type, options);
                })
            );

            try
            {
                var output = await _processor.ExecuteAsync(transform, request.Input, cancellationToken);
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
