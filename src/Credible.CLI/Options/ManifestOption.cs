using Credible.CLI.Manifest;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.CLI.Options;

public sealed class ManifestOption : Option<string?>
{
    public ManifestOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.Manifest, Globals.GlobalOptions.ManifestAlias)
    {
        Description =
            $"The project's {ProjectManifest.FileName} (or its directory) [default: {ManifestProvider.Variable}, or the "
            + $"first {ProjectManifest.FileName} in the current directory and its parents]";
        Arity = ArgumentArity.ExactlyOne;
        Recursive = true;

        Validators.Add(result =>
        {
            if (result.GetValue(this) is { Length: > 0 } path)
            {
                serviceProvider.GetRequiredService<IManifestProvider>().ExplicitPath = path;
            }
        });
    }
}
