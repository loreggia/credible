namespace Credible.CLI.Options;

public sealed class ClientIdOption : Option<string>
{
    private ClientIdOption()
        : base(Globals.GlobalOptions.ClientId, "The client ID to authenticate with (overrides the value from appsettings.json)")
    {
        Arity = ArgumentArity.ZeroOrOne;
        AddAlias(Globals.GlobalOptions.ClientIdAlias);
    }

    public static ClientIdOption Instance { get; } = new();
}
