using Credible.CLI.Commands.Transform;

namespace Credible.CLI.Commands;

public class TransformCommand : Command
{
    public TransformCommand()
        : base(Globals.Commands.Transform, "Generic file transformation. Use the specialized subcommands for i.e. JSON or ENV files")
    {
        AddAlias(Globals.Commands.TransformAlias);

        AddCommand(new TransformTextCommand());
        AddCommand(new TransformJsonCommand());
        AddCommand(new TransformEnvCommand());

        AddGlobalOption(new Option<string>("--file", "The file to transform").IsRequired().WithAlias("-f"));
        AddGlobalOption(new Option<string?>("--out-file", "If specified, will save the output to this file instead of transforming the file in place").WithAlias("-o"));
    }
}
