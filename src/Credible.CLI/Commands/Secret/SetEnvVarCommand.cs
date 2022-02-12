using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

public sealed class SetEnvVarCommand : Command
{
    public SetEnvVarCommand()
        : base(Globals.Commands.SetEnvVar, "Sets a secret as the value of an environment variable")
    {
        AddAlias(Globals.Commands.SetEnvVarAlias);

        AddOption(new Option<string>("--variable", "The name of the environment variable").WithAlias("-var").IsRequired());
        AddOption(new Option<string>("--secret", "The path/name of the secret in the form '<folder-name>/<subfolder-name>/<secret-name>'").WithAlias("-s").IsRequired());
        AddOption(new Option<bool>("--user", "Sets the environment variable for the current user instead of the current process environment").WithAlias("-u"));
        AddOption(new Option<bool>("--system", "Sets the environment variable for system instead of the current process environment").WithAlias("-sys"));
    }

    public class CommandHandler : ICommandHandler<SetEnvVarCommand>
    {
        private readonly IHttpClientProvider _httpClientProvider;
        private readonly ILogger<CommandHandler> _logger;

        public CommandHandler(IHttpClientProvider httpClientProvider, ILogger<CommandHandler> logger)
        {
            _httpClientProvider = httpClientProvider;
            _logger = logger;
        }

        public string Secret { get; set; } = null!;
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
            _logger.LogInformation("Setting {target} environment variable {variable} to secret {name}.", target, Variable, Secret);

            var client = await _httpClientProvider.Client.Value;

            try
            {
                var request = new GetSecretRequest(Secret);
                var result = await client.GetFromJsonAsync<GetSecretResponse>("/api/v1/Secrets", request);

                if (result != null)
                {
                    Environment.SetEnvironmentVariable(Variable, result.Value, EnvironmentVariableTarget.Process);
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
