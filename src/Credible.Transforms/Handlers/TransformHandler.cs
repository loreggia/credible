namespace Credible.Transforms.Handlers;

public abstract class TransformHandler<TOptions> : ITransformHandler<TOptions>
{
    async Task<string> ITransformHandler.ExecuteAsync(string input, object? options)
    {
        return await ExecuteAsync(input, (TOptions?)options);
    }

    public abstract Task<string> ExecuteAsync(string input, TOptions? options);
}
