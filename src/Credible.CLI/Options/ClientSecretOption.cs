namespace Credible.CLI.Options;

public sealed class ClientSecretOption : Option<string>
{
    private ClientSecretOption()
        : base(Globals.GlobalOptions.ClientSecret, "The client secret to authenticate with (overrides the value from appsettings.json)")
    {
        Arity = ArgumentArity.ZeroOrOne;
        AddAlias(Globals.GlobalOptions.ClientSecretAlias);
    }

    public static ClientSecretOption Instance { get; } = new();
}
