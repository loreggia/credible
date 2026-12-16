using Credible.CLI.Configuration;
using Credible.CLI.Manifest;

namespace Credible.CLI.Options;

public sealed class ScopeOption : Option<string?>
{
    public ScopeOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.Scope)
    {
        Description =
            "The folder that secret and transform paths are relative to, e.g. 'MyApp/Backend'; '/' for none (overrides "
            + $"the scope of {ProjectManifest.FileName} and {ScopeOptions.Variable}) [default: no scope]";
        Arity = ArgumentArity.ExactlyOne;
        Recursive = true;

        Validators.Add(result =>
        {
            if (result.GetValue(this) is { } scope)
            {
                serviceProvider.UpdateConfiguration(scope, ScopeOptions.Key);
            }
        });
    }
}
