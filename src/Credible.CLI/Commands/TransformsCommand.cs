namespace Credible.CLI.Commands;

public class TransformsCommand : Command
{
    public TransformsCommand()
        : base(Globals.Commands.Transform, "Execute file transformations")
    {
        AddAlias(Globals.Commands.TransformAlias);
    }
}
