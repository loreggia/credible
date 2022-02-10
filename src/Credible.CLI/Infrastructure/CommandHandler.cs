namespace Credible.CLI.Infrastructure;

// ReSharper disable once UnusedTypeParameter
public abstract class CommandHandler<T> : ICommandHandler
{
    public async Task<int> InvokeAsync(InvocationContext context)
    {
        return (int)await InvokeCommandAsync(context);
    }

    protected abstract Task<ExitCode> InvokeCommandAsync(InvocationContext context);
}
