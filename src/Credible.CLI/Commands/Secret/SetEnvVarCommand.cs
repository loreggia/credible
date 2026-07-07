using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

public sealed class SetEnvVarCommand : Command
{
    public static readonly Option<string> SecretOption = new("--secret", "-s")
    {
        Description = "The path/name of the secret in the form '<folder-name>/<subfolder-name>/<secret-name>'",
        Required = true
    };

    public static readonly Option<bool> SystemOption = new("--system", "-sys")
    {
        Description = "Sets the environment variable for system instead of the current process environment"
    };

    public static readonly Option<bool> UserOption = new("--user", "-u")
    {
        Description = "Sets the environment variable for the current user instead of the current process environment"
    };

    public static readonly Option<string> VariableOption = new("--variable", "-var")
    {
        Description = "The name of the environment variable",
        Required = true
    };

    public SetEnvVarCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.SetEnvVar, Globals.Commands.SetEnvVarAlias)
    {
        Description = "Sets a secret as the value of an environment variable";

        Add(VariableOption);
        Add(SecretOption);
        Add(UserOption);
        Add(SystemOption);

        SetAction(serviceProvider.GetCommandAction<SetEnvVarAction>());
    }

    public class SetEnvVarAction : AsynchronousCommandLineAction
    {
        private readonly IHttpClientProvider _httpClientProvider;
        private readonly ILogger<SetEnvVarAction> _logger;

        public SetEnvVarAction(IHttpClientProvider httpClientProvider, ILogger<SetEnvVarAction> logger)
        {
            _httpClientProvider = httpClientProvider;
            _logger = logger;
        }

        public override async Task<int> InvokeAsync(ParseResult parseResult, CancellationToken ct)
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
            _logger.LogInformation("Setting {target} environment variable {variable} to secret {name}.", target, variable, secret);

            var client = await _httpClientProvider.Client.Value;

            try
            {
                var result = await client.GetFromJsonAsync<GetSecretValueResponse>($"/api/v1/Secrets/{secret}");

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
