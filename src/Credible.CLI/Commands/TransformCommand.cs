namespace Credible.CLI.Commands;

public class TransformCommand : Command
{
    public TransformCommand()
        : base(Globals.Commands.Transform, "Execute file transformations")
    {
        AddAlias(Globals.Commands.TransformAlias);
    }
}
