using System.CommandLine;

namespace Credible.CLI.Commands;

public class TransformsCommand : Command
{
    public TransformsCommand()
        : base("transform", "Execute file transformations")
    {
        AddAlias("t");
    }
}
