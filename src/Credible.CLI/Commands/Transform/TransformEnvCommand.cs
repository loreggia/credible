namespace Credible.CLI.Commands.Transform;

public class TransformEnvCommand : Command
{
    public TransformEnvCommand()
        : base("env", "Transform a .env file")
    {
    }

    public class TransformEnvCommandHandler : CommandHandler<TransformJsonCommand>
    {
        protected override async Task<ExitCode> InvokeCommandAsync(InvocationContext context)
        {
            return ExitCode.Success;
        }
    }
}
