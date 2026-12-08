using Credible.CLI.Login;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.CLI.Options;

public sealed class ProfileOption : Option<string?>
{
    public ProfileOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.Profile)
    {
        Description =
            $"The profile of the CLI configuration, with its own server and environment [default: {ProfileProvider.Variable}, "
            + $"or '{ProfileProvider.DefaultName}']";
        Arity = ArgumentArity.ExactlyOne;
        Recursive = true;

        Validators.Add(result =>
        {
            if (result.GetValue(this) is not { Length: > 0 } name)
            {
                return;
            }

            if (!ProfileProvider.IsValidName(name))
            {
                result.AddError("Use letters, digits, '.', '_' and '-'.");
                return;
            }

            serviceProvider.GetRequiredService<IProfileProvider>().ExplicitName = name;
        });
    }
}
