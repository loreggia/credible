using Credible.CLI.Configuration;

namespace Credible.CLI.Options;

public sealed class ServerOption : Option<string?>
{
    public ServerOption(IServiceProvider serviceProvider)
        : base(Globals.GlobalOptions.Server, Globals.GlobalOptions.ServerAlias)
    {
        Description = "Specifies the server URL to connect to (overrides the value from appsettings.json)";
        Arity = ArgumentArity.ZeroOrOne;
        Recursive = true;

        Validators.Add(result =>
        {
            if (!Uri.TryCreate(result.GetValue(this), UriKind.Absolute, out var serverUri))
            {
                result.AddError("Must be a valid URI.");
                return;
            }

            serviceProvider.UpdateConfiguration(
                serverUri.ToString(),
                $"{ServerOptions.Section}:{nameof(ServerOptions.Url)}"
            );
        });
    }
}
