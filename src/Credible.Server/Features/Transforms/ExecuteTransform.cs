using Credible.Shared.Models.Transforms;
using Credible.Transforms;
using MediatR;

namespace Credible.Server.Features.Transforms;

public static class ExecuteTransform
{
    internal sealed class Handler : IRequestHandler<ExecuteTransformRequest, ExecuteTransformResponse>
    {
        private readonly ITransformFactory _factory;
        private readonly ILogger<Handler> _logger;
        private readonly ITransformProcessor _processor;

        public Handler(ITransformFactory factory, ITransformProcessor processor, ILogger<Handler> logger)
        {
            _factory = factory;
            _processor = processor;
            _logger = logger;
        }

        public async Task<ExecuteTransformResponse> Handle(ExecuteTransformRequest request, CancellationToken cancellationToken)
        {
            var transform = _factory.Create(
                request.Uid,
                request.Name,
                request
                    .Steps
                    .Select(s => new TransformStepDefinition(s.Uid, s.Name, s.Type, s.Options))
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
