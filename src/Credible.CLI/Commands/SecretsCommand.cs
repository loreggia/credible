using Credible.CLI.Commands.Secrets;

namespace Credible.CLI.Commands;

public class SecretsCommand : Command
{
    public SecretsCommand()
        : base(Globals.Commands.Secret, "Secret value handling")
    {
        AddAlias(Globals.Commands.SecretAlias);
        AddCommand(new SetEnvVarCommand());
    }
}
