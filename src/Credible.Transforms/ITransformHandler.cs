namespace Credible.Transforms;

public interface ITransformHandler
{
    Task<string> ExecuteAsync(string input, object? options, CancellationToken cancellationToken = default);
}

public interface ITransformHandler<in TOptions> : ITransformHandler
{
    Task<string> ExecuteAsync(string input, TOptions? options, CancellationToken cancellationToken = default);
}
