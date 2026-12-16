using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

public sealed class GetSecretCommand : Command
{
    public static readonly Option<string> SecretOption = new("--secret")
    {
        Description = "The path/name of the secret in the form '<folder-name>/<subfolder-name>/<secret-name>'",
        Required = true,
    };

    public static readonly Option<string> FormatOption = new("--format", "-f")
    {
        Description =
            "How to output the secret: "
            + "raw (the value on stdout), "
            + "github (mask it and add it to $GITHUB_ENV), "
            + "azure (set a secret Azure DevOps pipeline variable), "
            + "dotenv (a .env line), "
            + "shell (an export statement for eval), "
            + "teamcity (set an env. parameter of the TeamCity build; masked only if it is a password parameter)",
        DefaultValueFactory = _ => SecretOutput.Raw,
    };

    /// <summary>
    /// Reads a version of the value instead of the current one; see <c>secret versions</c>.
    /// </summary>
    public static readonly Option<int?> VersionOption = new("--version")
    {
        Description = "A version of the value to read instead of the current one (see 'secret versions')",
    };

    public static readonly Option<string> VariableOption = new("--variable", "-var")
    {
        Description = "The name of the variable to set (required for every format except raw)",
    };

    static GetSecretCommand()
    {
        FormatOption.AcceptOnlyFromAmong(SecretOutput.Formats);
    }

    public GetSecretCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.GetSecret, "Gets a secret value, either raw or in a format for a CI/CD pipeline")
    {
        Add(SecretOption);
        Add(FormatOption);
        Add(VariableOption);
        Add(VersionOption);
        Add(SecretExpiryCheck.FailOnExpiredOption);

        Validators.Add(result =>
        {
            var format = result.GetValue(FormatOption);
            var variable = result.GetValue(VariableOption);

            if (format is null || !SecretOutput.Formats.Contains(format))
            {
                // reported by AcceptOnlyFromAmong
                return;
            }

            if (variable is null)
            {
                if (format != SecretOutput.Raw)
                {
                    result.AddError($"Option '{VariableOption.Name}' is required for the format '{format}'.");
                }
            }
            else if (!SecretOutput.IsValidVariableName(variable))
            {
                result.AddError(
                    $"'{variable}' is not a valid variable name (letters, digits and underscores, not starting with a digit)."
                );
            }
        });

        SetAction(serviceProvider.GetCommandAction<GetSecretAction>());
    }

    public class GetSecretAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<GetSecretAction> _logger;
        private readonly IOptions<EnvironmentOptions> _options;
        private readonly IOptions<ScopeOptions> _scope;

        public GetSecretAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<GetSecretAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _options = options;
            _scope = scope;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var secret = _scope.Value.Resolve(parseResult.GetRequiredValue(SecretOption));
            var format = parseResult.GetRequiredValue(FormatOption);
            var variable = parseResult.GetValue(VariableOption) ?? string.Empty;

            var gitHubEnvFile = _environment.GetEnvironmentVariable("GITHUB_ENV");
            if (format == SecretOutput.GitHub && string.IsNullOrEmpty(gitHubEnvFile))
            {
                _logger.LogError("GITHUB_ENV is not set, the format 'github' only works in a GitHub Actions job.");
                return Globals.ExitCodes.InvalidArgument;
            }

            _logger.LogDebug("Getting secret {name} as {format}.", secret, format);

            var version = parseResult.GetValue(VersionOption);
            var result = await _apiClient.GetSecretValueAsync(secret, _options.Value.Name, version, ct);
            if (result.Kind == SecretKind.File)
            {
                _logger.LogError("{name} is a file secret, use 'secret get-file' to download it.", secret);
                return Globals.ExitCodes.InvalidArgument;
            }

            if (!SecretExpiryCheck.Check(_logger, secret, result, parseResult))
            {
                return Globals.ExitCodes.SecretExpired;
            }

            var value = result.Value ?? string.Empty;

            // stdout is for the secret only (logs go to stderr), always UTF-8 and without a BOM, so it can be piped
            await using var stdout = new StreamWriter(_environment.OpenStandardOutput(), new UTF8Encoding(false));

            switch (format)
            {
                case SecretOutput.GitHub:
                    // mask first, so the value can't show up in the log afterwards
                    await stdout.WriteAsync(SecretOutput.GitHubMask(value));
                    await stdout.FlushAsync(ct);
                    await File.AppendAllTextAsync(
                        gitHubEnvFile!,
                        SecretOutput.GitHubEnv(variable, value, $"ghadelimiter_{Guid.NewGuid():N}"),
                        new UTF8Encoding(false),
                        ct
                    );
                    _logger.LogInformation("Added {variable} to the job environment.", variable);
                    break;
                case SecretOutput.AzureDevOps:
                    await stdout.WriteAsync(SecretOutput.AzureDevOpsVariable(variable, value));
                    break;
                case SecretOutput.DotEnv:
                    await stdout.WriteAsync(SecretOutput.DotEnvLine(variable, value));
                    break;
                case SecretOutput.Shell:
                    await stdout.WriteAsync(SecretOutput.ShellExport(variable, value));
                    break;
                case SecretOutput.TeamCity:
                    await stdout.WriteAsync(SecretOutput.TeamCityParameter(variable, value));
                    break;
                default:
                    await stdout.WriteAsync(value);
                    break;
            }

            return Globals.ExitCodes.Success;
        }
    }
}
