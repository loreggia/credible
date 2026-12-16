using Credible.CLI.Configuration;
using Credible.Shared.Models.Environments;

namespace Credible.CLI.Options;

public sealed class EnvironmentOption : Option<string?>
{
    public EnvironmentOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.Environment, Globals.GlobalOptions.EnvironmentAlias)
    {
        Description =
            "The environment to read or set secret values for, e.g. 'staging' (overrides the value from appsettings.json "
            + $"and {EnvironmentOptions.Variable}) [default: the default values]";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            var name = result.GetValue(this);
            if (!EnvironmentNames.IsValid(name))
            {
                result.AddError($"Not a valid environment name. {EnvironmentNames.Rule}");
                return;
            }

            serviceProvider.UpdateConfiguration(name, EnvironmentOptions.Key);
        });
    }
}
