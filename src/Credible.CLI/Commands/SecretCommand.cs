using Credible.CLI.Commands.Secret;

namespace Credible.CLI.Commands;

public class SecretCommand : Command
{
    public SecretCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Secret, Globals.Commands.SecretAlias)
    {
        Description = "Secret value handling";
        Add(new SetEnvVarCommand(serviceProvider));
    }
}
