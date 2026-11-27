namespace Credible.CLI.Commands;

public sealed class EnvironmentCommand : Command
{
    public EnvironmentCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Environment, "Environment handling")
    {
        Aliases.Add(Globals.Commands.EnvironmentAlias);

        Add(ListCommands.Environments(serviceProvider));
    }
}
