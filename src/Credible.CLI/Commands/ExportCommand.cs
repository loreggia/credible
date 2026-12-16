using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Credible.CLI.Api;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Credible.CLI.Manifest;

namespace Credible.CLI.Commands;

/// <summary>
/// Writes the variables of the project's <c>credible.json</c> and of <c>--env</c> at once, in a format for a file,
/// a shell or a CI/CD pipeline.
/// </summary>
public sealed class ExportCommand : Command
{
    public static readonly Option<string> FormatOption = new("--format", "-f")
    {
        Description =
            "How to write the variables: "
            + "dotenv (.env lines), "
            + "shell (export statements for eval), "
            + "json (an object), "
            + "properties (a Java .properties file), "
            + "github (mask them and add them to $GITHUB_ENV), "
            + "azure (set secret Azure DevOps pipeline variables), "
            + "teamcity (set env. parameters of the TeamCity build; masked only if they are password parameters), "
            + "dotnet-user-secrets (merge them into the project's user secrets, with '__' in names as ':')",
        DefaultValueFactory = _ => SecretOutput.DotEnv,
    };

    public static readonly Option<string> OutOption = new("--out", "-o")
    {
        Description =
            "The file to write instead of stdout (dotenv, shell, json, properties); it's replaced, and only readable "
            + "by the current user on Linux and macOS",
    };

    public static readonly Option<string> UserSecretsIdOption = new("--user-secrets-id")
    {
        Description =
            "The UserSecretsId for dotnet-user-secrets [default: the UserSecretsId of the project file in the current directory]",
    };

    /// <summary>
    /// The formats of <c>export</c>.
    /// </summary>
    public static readonly string[] Formats =
    [
        SecretOutput.DotEnv,
        SecretOutput.Shell,
        SecretOutput.Json,
        SecretOutput.Properties,
        SecretOutput.GitHub,
        SecretOutput.AzureDevOps,
        SecretOutput.TeamCity,
        SecretOutput.DotNetUserSecrets,
    ];

    /// <summary>
    /// The formats that can be written to a file with <c>--out</c>.
    /// </summary>
    private static readonly string[] FileFormats =
    [
        SecretOutput.DotEnv,
        SecretOutput.Shell,
        SecretOutput.Json,
        SecretOutput.Properties,
    ];

    /// <summary>
    /// The formats whose names have to be valid shell and pipeline variable names.
    /// </summary>
    private static readonly string[] VariableFormats =
    [
        SecretOutput.DotEnv,
        SecretOutput.Shell,
        SecretOutput.GitHub,
        SecretOutput.AzureDevOps,
        SecretOutput.TeamCity,
    ];

    static ExportCommand()
    {
        FormatOption.AcceptOnlyFromAmong(Formats);
    }

    public ExportCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.Export,
            $"Writes the secrets of {ProjectManifest.FileName}'s env and --env at once, e.g. as a .env file or for a CI/CD pipeline"
        )
    {
        Add(FormatOption);
        Add(OutOption);
        Add(SecretVariables.EnvOption);
        Add(UserSecretsIdOption);
        Add(SecretExpiryCheck.FailOnExpiredOption);

        Validators.Add(result =>
        {
            var format = result.GetValue(FormatOption);
            if (result.GetValue(OutOption) is not null && format is not null && !FileFormats.Contains(format))
            {
                result.AddError($"Option '{OutOption.Name}' can't be used with the format '{format}'.");
            }

            if (result.GetValue(UserSecretsIdOption) is not null && format != SecretOutput.DotNetUserSecrets)
            {
                result.AddError(
                    $"Option '{UserSecretsIdOption.Name}' is only for the format '{SecretOutput.DotNetUserSecrets}'."
                );
            }
        });

        SetAction(serviceProvider.GetCommandAction<ExportAction>());
    }

    public class ExportAction : CliCommandAction
    {
        private static readonly UTF8Encoding Utf8 = new(false);

        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<ExportAction> _logger;
        private readonly IManifestProvider _manifestProvider;
        private readonly IOptions<EnvironmentOptions> _options;
        private readonly IOptions<ScopeOptions> _scope;

        public ExportAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IManifestProvider manifestProvider,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<ExportAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _manifestProvider = manifestProvider;
            _options = options;
            _scope = scope;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var format = parseResult.GetRequiredValue(FormatOption);
            var variables = SecretVariables.Collect(_manifestProvider.Get(), parseResult, _scope.Value);
            if (variables.Count == 0)
            {
                _logger.LogError(
                    "Nothing to export: add secrets to the env of {manifest}, or pass {option} NAME=Folder/Secret.",
                    ProjectManifest.FileName,
                    SecretVariables.EnvOption.Name
                );
                return Globals.ExitCodes.InvalidArgument;
            }

            if (VariableFormats.Contains(format))
            {
                var invalid = variables.Where(v => !SecretOutput.IsValidVariableName(v.Name)).ToList();
                if (invalid.Count > 0)
                {
                    _logger.LogError(
                        "Not valid variable names for the format '{format}' (letters, digits and underscores, not starting with a digit): {names}",
                        format,
                        string.Join(", ", invalid.Select(v => v.Name))
                    );
                    return Globals.ExitCodes.InvalidArgument;
                }
            }

            var gitHubEnvFile = _environment.GetEnvironmentVariable("GITHUB_ENV");
            if (format == SecretOutput.GitHub && string.IsNullOrEmpty(gitHubEnvFile))
            {
                _logger.LogError("GITHUB_ENV is not set, the format 'github' only works in a GitHub Actions job.");
                return Globals.ExitCodes.InvalidArgument;
            }

            string? userSecretsPath = null;
            if (format == SecretOutput.DotNetUserSecrets)
            {
                userSecretsPath = UserSecrets.GetPath(parseResult.GetValue(UserSecretsIdOption), _environment, _logger);
            }

            var values = await SecretVariables.ReadAsync(
                _apiClient,
                variables,
                _options.Value.Name,
                _logger,
                parseResult,
                ct
            );

            switch (format)
            {
                case SecretOutput.GitHub:
                    await WriteGitHubAsync(values, gitHubEnvFile!, ct);
                    break;
                case SecretOutput.DotNetUserSecrets:
                    await UserSecrets.MergeAsync(userSecretsPath!, values, ct);
                    _logger.LogInformation("Wrote {count} secrets to {path}.", values.Count, userSecretsPath);
                    break;
                default:
                    await WriteAsync(Format(format, values), parseResult.GetValue(OutOption), ct);
                    break;
            }

            return Globals.ExitCodes.Success;
        }

        /// <summary>
        /// The output of the formats that are written to stdout or a file.
        /// </summary>
        public static string Format(string format, IReadOnlyList<SecretVariable> values) =>
            format switch
            {
                SecretOutput.Json => FormatJson(values),
                _ => string.Concat(
                    values.Select(v =>
                        format switch
                        {
                            SecretOutput.Shell => SecretOutput.ShellExport(v.Name, v.Value),
                            SecretOutput.Properties => SecretOutput.PropertiesLine(v.Name, v.Value),
                            SecretOutput.AzureDevOps => SecretOutput.AzureDevOpsVariable(v.Name, v.Value),
                            SecretOutput.TeamCity => SecretOutput.TeamCityParameter(v.Name, v.Value),
                            _ => SecretOutput.DotEnvLine(v.Name, v.Value),
                        }
                    )
                ),
            };

        private static string FormatJson(IReadOnlyList<SecretVariable> values)
        {
            using var buffer = new MemoryStream();
            using (
                var writer = new Utf8JsonWriter(
                    buffer,
                    new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }
                )
            )
            {
                writer.WriteStartObject();
                foreach (var value in values)
                {
                    writer.WriteString(value.Name, value.Value);
                }

                writer.WriteEndObject();
            }

            return Utf8.GetString(buffer.ToArray()) + "\n";
        }

        private async Task WriteGitHubAsync(
            IReadOnlyList<SecretVariable> values,
            string gitHubEnvFile,
            CancellationToken ct
        )
        {
            await using var stdout = new StreamWriter(_environment.OpenStandardOutput(), Utf8);
            // mask all of them first, so no value can show up in the log afterwards
            foreach (var value in values)
            {
                await stdout.WriteAsync(SecretOutput.GitHubMask(value.Value));
            }

            await stdout.FlushAsync(ct);

            var entries = string.Concat(
                values.Select(v => SecretOutput.GitHubEnv(v.Name, v.Value, $"ghadelimiter_{Guid.NewGuid():N}"))
            );
            await File.AppendAllTextAsync(gitHubEnvFile, entries, Utf8, ct);
            _logger.LogInformation(
                "Added {variables} to the job environment.",
                string.Join(", ", values.Select(v => v.Name))
            );
        }

        private async Task WriteAsync(string content, string? outPath, CancellationToken ct)
        {
            if (outPath is null)
            {
                // stdout is for the output only (logs go to stderr), always UTF-8 and without a BOM
                await using var stdout = new StreamWriter(_environment.OpenStandardOutput(), Utf8);
                await stdout.WriteAsync(content);
                return;
            }

            var path = Path.GetFullPath(outPath, _environment.CurrentDirectory);
            await PrivateFile.WriteAsync(path, Utf8.GetBytes(content), ct);
            _logger.LogInformation("Wrote {path}.", path);
        }
    }
}
