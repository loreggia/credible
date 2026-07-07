namespace Credible.CLI.Options;

public sealed class VerboseOption : Option<bool>
{
    public VerboseOption()
        : base(Globals.GlobalOptions.Verbose, "Show verbose logging output")
    {
        Arity = ArgumentArity.ZeroOrOne;
        Aliases.Add(Globals.GlobalOptions.VerboseAlias);
    }
}
