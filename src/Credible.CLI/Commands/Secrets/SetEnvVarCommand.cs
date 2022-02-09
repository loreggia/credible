using System.CommandLine;
using System.CommandLine.Invocation;
using Microsoft.Extensions.Logging;

namespace Credible.CLI.Commands.Secrets;

public class SetEnvVarCommand : Command
{
    public SetEnvVarCommand()
        : base("setenv", "Sets a secret as the value of an environment variable.")
    {
        AddOption(new Option<string>("variable", "The name of the environment variable."));
        AddOption(new Option<string>("name", "The name of the secret."));
        AddOption(new Option<bool>("user", "Sets the environment variable for the current user instead of the current process environment."));
        AddOption(new Option<bool>("system", "Sets the environment variable for system instead of the current process environment."));
    }

    public class CommandHandler : ICommandHandler<SetEnvVarCommand>
    {
        private readonly ILogger<CommandHandler> _logger;

        public CommandHandler(ILogger<CommandHandler> logger)
        {
            _logger = logger;
        }

        public string Name { get; set; } = null!;
        public bool System { get; set; }
        public bool User { get; set; }
        public string Variable { get; set; } = null!;

        public async Task<int> InvokeAsync(InvocationContext context)
        {
            var target = EnvironmentVariableTarget.Process;
            if (User)
            {
                target = EnvironmentVariableTarget.User;
            }
            if (System)
            {
                target = EnvironmentVariableTarget.Machine;
            }
            _logger.LogInformation("Setting {target} environment variable {variable} to secret {name}.", target, Variable, Name);
            Environment.SetEnvironmentVariable(Variable, "TODO", EnvironmentVariableTarget.Process);
            return 0;
        }
    }
}
