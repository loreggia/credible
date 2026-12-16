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
        Add(new SecretVersionsCommand(serviceProvider));
        Add(ListCommands.Secrets(serviceProvider));
        Add(new SetSecretCommand(serviceProvider));
        Add(SecretChangeCommands.Delete(serviceProvider));
        Add(SecretChangeCommands.Revoke(serviceProvider));
        Add(SecretChangeCommands.Unrevoke(serviceProvider));
        Add(SecretChangeCommands.Rename(serviceProvider));
        Add(SecretChangeCommands.Move(serviceProvider));
    }
}
