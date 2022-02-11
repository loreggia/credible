namespace Credible.CLI.Commands.Transform;

public class TransformJsonCommand : Command
{
    public TransformJsonCommand()
        : base("json", "Transform a JSON file")
    {
    }

    public class TransformJsonCommandHandler : CommandHandler<TransformJsonCommand>
    {
        protected override async Task<ExitCode> InvokeCommandAsync(InvocationContext context)
        {
            return ExitCode.Success;
        }
    }
}
