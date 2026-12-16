using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Sets a secret's value, creating the secret if it doesn't exist: the default value, or with an environment that
/// environment's override. Each value that's set is a new version, which replaces a revoked one. Writes nothing on
/// success; the version with <c>--verbose</c>.
/// </summary>
public sealed class SetSecretCommand : Command
{
    public static readonly Option<string> ValueOption = new("--value")
    {
        Description = "The value (visible in the process list and the shell history: prefer --stdin)",
    };

    public static readonly Option<bool> StdinOption = new("--stdin")
    {
        Description = "Read the value from stdin, without one trailing line break",
    };

    public static readonly Option<FileInfo> FileOption = new("--file")
    {
        Description = "Upload this file as the value of a file secret",
    };

    public static readonly Option<string> KindOption = new("--kind")
    {
        Description = "Whether the secret holds a value or a file [default: file with --file, otherwise value]",
    };

    static SetSecretCommand()
    {
        KindOption.AcceptOnlyFromAmong("value", "file");
    }

    public static readonly Option<bool> NoCreateOption = new("--no-create")
    {
        Description = "Only change an existing secret; fail if it doesn't exist",
    };

    public static readonly Option<bool> CreateFoldersOption = new("--create-folders")
    {
        Description = "Create the folders of the path that don't exist",
    };

    public SetSecretCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.Set,
            "Sets a secret's value (the environment's override with -e), creating the secret if it doesn't exist"
        )
    {
        Add(GetSecretCommand.SecretOption);
        Add(ValueOption);
        Add(StdinOption);
        Add(FileOption);
        Add(KindOption);
        Add(SecretExpires.Option);
        Add(NoCreateOption);
        Add(CreateFoldersOption);

        Validators.Add(result =>
        {
            var sources = new[]
            {
                result.GetResult(ValueOption) != null,
                result.GetValue(StdinOption),
                result.GetResult(FileOption) != null,
            }.Count(s => s);
            if (sources != 1)
            {
                result.AddError("Give the value with exactly one of --value, --stdin and --file.");
            }
            else if (result.GetResult(FileOption) != null && result.GetValue(KindOption) == "value")
            {
                result.AddError("--file sets a file secret, not a value secret.");
            }
            else if (result.GetResult(FileOption) == null && result.GetValue(KindOption) == "file")
            {
                result.AddError("A file secret's value is a file: use --file.");
            }
        });

        SetAction(serviceProvider.GetCommandAction<SetSecretAction>());
    }

    public sealed class SetSecretAction : CliCommandAction
    {
        private const string DefaultContentType = "application/octet-stream";

        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<SetSecretAction> _logger;
        private readonly IOptions<EnvironmentOptions> _options;
        private readonly IOptions<ScopeOptions> _scope;
        private readonly TimeProvider _timeProvider;

        public SetSecretAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            TimeProvider timeProvider,
            ILogger<SetSecretAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _options = options;
            _scope = scope;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        // the server names what it didn't find: the folder, the environment or the secret
        protected override int GetNotFoundExitCode(ApiRequestException exception) =>
            exception.ServerMessage?.StartsWith("The folder ", StringComparison.Ordinal) == true
                ? Globals.ExitCodes.FolderNotFound
                : NotFoundExitCode;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var path = _scope.Value.Resolve(parseResult.GetRequiredValue(GetSecretCommand.SecretOption));

            DateTimeOffset? expiresAt = null;
            if (parseResult.GetValue(SecretExpires.Option) is { } expires)
            {
                SecretExpires.TryParse(expires, _timeProvider, out var at);
                expiresAt = at;
            }

            string? value = null;
            SecretFileUpload? file = null;
            if (parseResult.GetValue(FileOption) is { } fileInfo)
            {
                if (!fileInfo.Exists)
                {
                    _logger.LogError("The file {path} does not exist.", fileInfo.FullName);
                    return Globals.ExitCodes.FileNotFound;
                }

                file = new SecretFileUpload(
                    fileInfo.Name,
                    DefaultContentType,
                    await File.ReadAllBytesAsync(fileInfo.FullName, ct)
                );
            }
            else if (parseResult.GetValue(StdinOption))
            {
                value = await ReadStdinAsync(ct);
            }
            else
            {
                value = parseResult.GetValue(ValueOption) ?? "";
            }

            var request = new SetSecretValueRequest(
                path,
                value,
                _options.Value.Name,
                parseResult.GetValue(KindOption) switch
                {
                    "value" => SecretKind.Value,
                    "file" => SecretKind.File,
                    _ => null,
                },
                !parseResult.GetValue(NoCreateOption),
                parseResult.GetValue(CreateFoldersOption)
            )
            {
                ExpiresAt = expiresAt,
            };
            var response = await _apiClient.SetSecretValueAsync(request, file, ct);

            _logger.LogInformation(
                "{action} {path}, version {version}.",
                response.Created ? "Created" : "Set",
                path,
                response.Version
            );
            return Globals.ExitCodes.Success;
        }

        /// <summary>
        /// Reads the value from stdin, without the line break that <c>echo</c> adds.
        /// </summary>
        private async Task<string> ReadStdinAsync(CancellationToken ct)
        {
            using var reader = new StreamReader(_environment.OpenStandardInput(), new UTF8Encoding(false));
            var value = await reader.ReadToEndAsync(ct);
            if (value.EndsWith("\r\n", StringComparison.Ordinal))
            {
                return value[..^2];
            }

            return value.EndsWith('\n') ? value[..^1] : value;
        }
    }
}
