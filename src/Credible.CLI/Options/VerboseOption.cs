namespace Credible.CLI.Options;

public sealed class VerboseOption : Option<bool>
{
    public VerboseOption()
        : base(Globals.GlobalOptions.Verbose, Globals.GlobalOptions.VerboseAlias)
    {
        Description = "Show verbose logging output";
        Arity = ArgumentArity.ZeroOrOne;
    }
}
