namespace Credible.CLI.Options;

public sealed class ServerOption : Option<string?>
{
    private ServerOption()
        : base(Globals.GlobalOptions.Server, "Specifies the server URL to connect to. Overrides the value from appsettings.json.")
    {
        Arity = ArgumentArity.ZeroOrOne;
        AddAlias(Globals.GlobalOptions.ServerAlias);
    }

    public static ServerOption Instance { get; } = new();
}
