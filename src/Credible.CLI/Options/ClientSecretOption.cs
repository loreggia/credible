using Credible.CLI.Configuration;

namespace Credible.CLI.Options;

public sealed class ClientSecretOption : Option<string>
{
    public ClientSecretOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.ClientSecret, Globals.GlobalOptions.ClientSecretAlias)
    {
        Description = "The client secret to authenticate with (overrides the value from appsettings.json)";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            serviceProvider.UpdateConfiguration(
                result.GetValue(this),
                $"{AuthenticationOptions.Section}:{nameof(AuthenticationOptions.ClientSecret)}"
            );
        });
    }
}
