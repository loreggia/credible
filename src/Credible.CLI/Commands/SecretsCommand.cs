using System.CommandLine;

namespace Credible.CLI.Commands;

public class SecretsCommand : Command
{
    public SecretsCommand()
        : base("secret", "Secret value handling")
    {
        AddAlias("s");
    }
}
