namespace Credible.CLI.Options;

public sealed class VerboseOption : Option<bool>
{
    private VerboseOption()
        : base(Globals.GlobalOptions.Verbose, "Show verbose logging output")
    {
        Arity = ArgumentArity.ZeroOrOne;
        AddAlias(Globals.GlobalOptions.VerboseAlias);
    }

    public static VerboseOption Instance { get; } = new();
}
