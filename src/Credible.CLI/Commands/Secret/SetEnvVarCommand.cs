using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

public sealed class SetEnvVarCommand : Command
{
    public static readonly Option<string> SecretOption = new("--secret")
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
        Add(SecretExpiryCheck.FailOnExpiredOption);

        SetAction(serviceProvider.GetCommandAction<SetEnvVarAction>());
    }

    public class SetEnvVarAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<SetEnvVarAction> _logger;
        private readonly IOptions<EnvironmentOptions> _options;

        public SetEnvVarAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<EnvironmentOptions> options,
            ILogger<SetEnvVarAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _options = options;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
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

            var result = await _apiClient.GetSecretValueAsync(secret, _options.Value.Name, null, ct);
            if (result.Kind == SecretKind.File)
            {
                _logger.LogError("{name} is a file secret, use 'secret get-file' to download it.", secret);
                return Globals.ExitCodes.InvalidArgument;
            }

            if (!SecretExpiryCheck.Check(_logger, secret, result, parseResult))
            {
                return Globals.ExitCodes.SecretExpired;
            }

            _environment.SetEnvironmentVariable(variable, result.Value, target);
            _logger.LogInformation("Done.");

            return Globals.ExitCodes.Success;
        }
    }
}
