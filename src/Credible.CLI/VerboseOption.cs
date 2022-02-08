using System.CommandLine;

namespace Credible.CLI;

public class VerboseOption : Option<bool>
{
    private VerboseOption()
        : base("--verbose", "Show verbose logging output")
    {
    }

    public static VerboseOption Instance { get; } = new VerboseOption
    {
        Arity = ArgumentArity.ZeroOrOne
    };
}
