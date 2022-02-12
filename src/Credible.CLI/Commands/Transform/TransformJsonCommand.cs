namespace Credible.CLI.Commands.Transform;

public class TransformJsonCommand : Command
{
    public TransformJsonCommand()
        : base("json", "Transform a JSON file")
    {
    }

    public class TransformJsonCommandHandler : ICommandHandler<TransformJsonCommand>
    {
        public async Task<int> InvokeAsync(InvocationContext context)
        {
            return Globals.ExitCodes.Success;
        }
    }
}
