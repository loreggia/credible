using Credible.CLI.Commands.Secret;

namespace Credible.CLI.Commands;

public class SecretCommand : Command
{
    public SecretCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Secret, "Secret value handling")
    {
        Aliases.Add(Globals.Commands.SecretAlias);
        Add(new GetSecretCommand(serviceProvider));
        Add(new GetSecretFileCommand(serviceProvider));
        Add(new SetEnvVarCommand(serviceProvider));
        Add(new SecretVersionsCommand(serviceProvider));
        Add(ListCommands.Secrets(serviceProvider));
    }
}
