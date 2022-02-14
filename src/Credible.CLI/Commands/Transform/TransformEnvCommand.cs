namespace Credible.CLI.Commands.Transform;

public class TransformEnvCommand : Command
{
    public TransformEnvCommand()
        : base("env", "Transform a .env file")
    {
    }

    public class TransformEnvCommandHandler : ICommandHandler<TransformJsonCommand>
    {
        public Task<int> InvokeAsync(InvocationContext context)
        {
            return Task.FromResult(Globals.ExitCodes.Success);
        }
    }
}
