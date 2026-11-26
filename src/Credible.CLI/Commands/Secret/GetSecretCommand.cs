using System.Net;
using System.Text;
using Credible.CLI.Api;

namespace Credible.CLI.Commands.Secret;

public sealed class GetSecretCommand : Command
{
    public static readonly Option<string> FormatOption = new("--format", "-f")
    {
        Description =
            "How to output the secret: "
            + "raw (the value on stdout), "
            + "github (mask it and add it to $GITHUB_ENV), "
            + "azure (set a secret Azure DevOps pipeline variable), "
            + "dotenv (a .env line), "
            + "shell (an export statement for eval)",
        DefaultValueFactory = _ => SecretOutput.Raw,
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
        Add(SetEnvVarCommand.SecretOption);
        Add(FormatOption);
        Add(VariableOption);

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

    public class GetSecretAction : AsynchronousCommandLineAction
    {
        private readonly IApiClient _apiClient;
        private readonly ILogger<GetSecretAction> _logger;

        public GetSecretAction(IApiClient apiClient, ILogger<GetSecretAction> logger)
        {
            _apiClient = apiClient;
            _logger = logger;
        }

        public override async Task<int> InvokeAsync(ParseResult parseResult, CancellationToken ct)
        {
            var secret = parseResult.GetRequiredValue(SetEnvVarCommand.SecretOption);
            var format = parseResult.GetRequiredValue(FormatOption);
            var variable = parseResult.GetValue(VariableOption) ?? string.Empty;

            var gitHubEnvFile = Environment.GetEnvironmentVariable("GITHUB_ENV");
            if (format == SecretOutput.GitHub && string.IsNullOrEmpty(gitHubEnvFile))
            {
                _logger.LogError("GITHUB_ENV is not set, the format 'github' only works in a GitHub Actions job.");
                return Globals.ExitCodes.InvalidArgument;
            }

            _logger.LogDebug("Getting secret {name} as {format}.", secret, format);

            string value;
            try
            {
                var result = await _apiClient.GetSecretValueAsync(secret, ct);
                value = result?.Value ?? string.Empty;
            }
            catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound)
            {
                _logger.LogError("The secret {name} could not be found.", secret);
                return Globals.ExitCodes.SecretNotFound;
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to get the secret {name}: {error}", secret, ex.Message);
                _logger.LogDebug(ex, "GetSecret exception");
                return Globals.ExitCodes.UnknownError;
            }

            // stdout is for the secret only (logs go to stderr), always UTF-8 and without a BOM, so it can be piped
            await using var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));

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
                default:
                    await stdout.WriteAsync(value);
                    break;
            }

            return Globals.ExitCodes.Success;
        }
    }
}
