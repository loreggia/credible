using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Credible.Transforms;

public class TransformProcessor : ITransformProcessor
{
    private readonly ILogger<TransformProcessor> _logger;
    private readonly Stopwatch _stopwatch;

    public TransformProcessor(ILogger<TransformProcessor> logger)
    {
        _logger = logger;
        _stopwatch = new Stopwatch();
    }

    public async Task<string> ExecuteAsync(
        Transform transform,
        string input,
        CancellationToken cancellationToken = default
    )
    {
        using var scope = _logger.BeginScope("Executing transform '{name}' ({uid})", transform.Name, transform.Uid);

        var content = input;

        foreach (var step in transform.Steps)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (step.Handler == null)
            {
                _logger.LogDebug("Step '{name}' ({uid}) has no handler set, skipping.", step.Name, step.Uid);
                continue;
            }

            _logger.LogDebug(
                "Executing step '{name}' ({uid}) with handler {type}.",
                step.Name,
                step.Uid,
                step.Handler.GetType().AssemblyQualifiedName
            );
            _stopwatch.Restart();
            content = await step.Handler.ExecuteAsync(content, step.Options, cancellationToken);
            _stopwatch.Stop();
            _logger.LogDebug("Step finished: '{name}' ({uid}) in {duration}.", step.Name, step.Uid, _stopwatch.Elapsed);
        }

        return content;
    }
}
