using Credible.CLI.Api;

namespace Credible.CLI.Commands.Secret;

public sealed class SetEnvVarCommand : Command
{
    public static readonly Option<string> SecretOption = new("--secret", "-s")
    {
        Description = "The path/name of the secret in the form '<folder-name>/<subfolder-name>/<secret-name>'",
        Required = true,
    };

    public static readonly Option<bool> SystemOption = new("--system", "-sys")
    {
        Description = "Sets the environment variable for system instead of the current process environment",
    };

    public static readonly Option<bool> UserOption = new("--user", "-u")
    {
        Description = "Sets the environment variable for the current user instead of the current process environment",
    };

    public static readonly Option<string> VariableOption = new("--variable", "-var")
    {
        Description = "The name of the environment variable",
        Required = true,
    };

    public SetEnvVarCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.SetEnvVar,
            "Sets a secret as the value of an environment variable (only --user/--system outlive the CLI process, and only on Windows; in a pipeline use 'secret get')"
        )
    {
        Aliases.Add(Globals.Commands.SetEnvVarAlias);

        Add(VariableOption);
        Add(SecretOption);
        Add(UserOption);
        Add(SystemOption);

        SetAction(serviceProvider.GetCommandAction<SetEnvVarAction>());
    }

    public class SetEnvVarAction : AsynchronousCommandLineAction
    {
        private readonly IApiClient _apiClient;
        private readonly ILogger<SetEnvVarAction> _logger;

        public SetEnvVarAction(IApiClient apiClient, ILogger<SetEnvVarAction> logger)
        {
            _apiClient = apiClient;
            _logger = logger;
        }

        public override async Task<int> InvokeAsync(ParseResult parseResult, CancellationToken ct = default)
        {
            var secret = parseResult.GetRequiredValue(SecretOption);
            var system = parseResult.GetValue(SystemOption);
            var user = parseResult.GetValue(UserOption);
            var variable = parseResult.GetRequiredValue(VariableOption);

            var target = EnvironmentVariableTarget.Process;
            if (user)
            {
                target = EnvironmentVariableTarget.User;
            }
            if (system)
            {
                target = EnvironmentVariableTarget.Machine;
            }
            _logger.LogInformation(
                "Setting {target} environment variable {variable} to secret {name}.",
                target,
                variable,
                secret
            );

            try
            {
                var result = await _apiClient.GetSecretValueAsync(secret, ct);

                if (result != null)
                {
                    Environment.SetEnvironmentVariable(variable, result.Value, target);
                    _logger.LogInformation("Done.");
                }
                else
                {
                    _logger.LogError("Secret not found.");
                    return Globals.ExitCodes.UnknownError;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to set the environment variable: {error}", ex.Message);
                _logger.LogDebug(ex, "SetEnvVar exception");
                return Globals.ExitCodes.UnknownError;
            }

            return Globals.ExitCodes.Success;
        }
    }
}
