using Credible.CLI.Configuration;

namespace Credible.CLI.Options;

public sealed class ClientKeyOption : Option<string>
{
    public ClientKeyOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.ClientKey, Globals.GlobalOptions.ClientKeyAlias)
    {
        Description =
            "The client's private key to authenticate with, as PEM or the path of a PEM file (overrides the value from appsettings.json)";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            serviceProvider.UpdateConfiguration(
                result.GetValue(this),
                $"{AuthenticationOptions.Section}:{nameof(AuthenticationOptions.ClientKey)}"
            );
        });
    }
}
