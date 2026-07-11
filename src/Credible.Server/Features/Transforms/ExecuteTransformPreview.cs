using Credible.Server.Infrastructure;
using Credible.Shared.Models.Transforms;
using Credible.Transforms;

namespace Credible.Server.Features.Transforms;

public static class ExecuteTransformPreview
{
    public sealed class Handler : IRequestHandler<ExecuteTransformPreviewRequest, ExecuteTransformPreviewResponse>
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

        public async Task<ExecuteTransformPreviewResponse> HandleAsync(ExecuteTransformPreviewRequest request, CancellationToken cancellationToken = default)
        {
            var transform = _factory.Create(
                null,
                null,
                request
                    .Steps
                    .Select(s => new TransformStepDefinition(null, null, s.Type, s.Options))
                );

            try
            {
                var output = await _processor.ExecuteAsync(transform, request.Input, cancellationToken);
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
