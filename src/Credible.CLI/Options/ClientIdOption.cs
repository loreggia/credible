using Credible.CLI.Configuration;

namespace Credible.CLI.Options;

public sealed class ClientIdOption : Option<string>
{
    public ClientIdOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.ClientId, Globals.GlobalOptions.ClientIdAlias)
    {
        Description = "The client ID to authenticate with (overrides the value from appsettings.json)";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            serviceProvider.UpdateConfiguration(
                result.GetValue(this),
                $"{AuthenticationOptions.Section}:{nameof(AuthenticationOptions.ClientId)}"
            );
        });
    }
}
