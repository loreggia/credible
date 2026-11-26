using Microsoft.Extensions.Logging.Abstractions;

namespace Credible.Transforms.Tests;

public class TransformProcessorTest
{
    private readonly TransformProcessor _processor = new(NullLogger<TransformProcessor>.Instance);

    [Test]
    public async Task Steps_RunInOrder_EachOnThePreviousOutput()
    {
        var transform = new Transform(null, "t", Step(new AppendHandler(), "1"), Step(new AppendHandler(), "2"));

        var result = await _processor.ExecuteAsync(transform, "x");

        await Assert.That(result).IsEqualTo("x12");
    }

    [Test]
    public async Task StepWithoutHandler_IsSkipped()
    {
        var transform = new Transform(null, "t", new TransformStep(null, "none"), Step(new AppendHandler(), "1"));

        var result = await _processor.ExecuteAsync(transform, "x");

        await Assert.That(result).IsEqualTo("x1");
    }

    [Test]
    public async Task NoSteps_ReturnsInput()
    {
        await Assert.That(await _processor.ExecuteAsync(new Transform(null, "t"), "x")).IsEqualTo("x");
    }

    [Test]
    public async Task Cancelled_Throws()
    {
        var transform = new Transform(null, "t", Step(new AppendHandler(), "1"));

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _processor.ExecuteAsync(transform, "x", new CancellationToken(canceled: true))
        );
    }

    [Test]
    public async Task FailingStep_Throws()
    {
        var transform = new Transform(null, "t", Step(new FailingHandler(), null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _processor.ExecuteAsync(transform, "x"));
    }

    private static TransformStep Step(ITransformHandler handler, object? options) =>
        new(Guid.NewGuid(), null) { Handler = handler, Options = options };

    private sealed class AppendHandler : ITransformHandler
    {
        public Task<string> ExecuteAsync(
            string input,
            object? options,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(input + options);
    }

    private sealed class FailingHandler : ITransformHandler
    {
        public Task<string> ExecuteAsync(
            string input,
            object? options,
            CancellationToken cancellationToken = default
        ) => throw new InvalidOperationException("failed");
    }
}
