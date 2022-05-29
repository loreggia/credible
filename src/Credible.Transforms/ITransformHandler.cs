namespace Credible.Transforms;

public interface ITransformHandler
{
    Task<string> ExecuteAsync(string input, object? options);
}

public interface ITransformHandler<in TOptions> : ITransformHandler
{
    Task<string> ExecuteAsync(string input, TOptions? options);
}
