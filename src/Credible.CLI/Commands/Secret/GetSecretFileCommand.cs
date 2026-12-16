using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands.Secret;

public sealed class GetSecretFileCommand : Command
{
    /// <summary>
    /// A file secret has one file now; the option is accepted and ignored for one release.
    /// </summary>
    public static readonly Option<string> FileOption = new("--file", "-f")
    {
        Description = "Deprecated and ignored: a file secret has one file",
    };

    public static readonly Option<string> OutOption = new("--out", "-o")
    {
        Description =
            "Where to save the file: a file path, a directory (keeps the file's name) or '-' for stdout "
            + "[default: the file's name in the current directory]",
    };

    public GetSecretFileCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.GetSecretFile, "Downloads the file of a file secret")
    {
        Add(GetSecretCommand.SecretOption);
        Add(FileOption);
        Add(OutOption);
        Add(GetSecretCommand.VersionOption);
        Add(SecretExpiryCheck.FailOnExpiredOption);

        SetAction(serviceProvider.GetCommandAction<GetSecretFileAction>());
    }

    public class GetSecretFileAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<GetSecretFileAction> _logger;
        private readonly IOptions<EnvironmentOptions> _options;
        private readonly IOptions<ScopeOptions> _scope;

        public GetSecretFileAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<GetSecretFileAction> logger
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
            var secretPath = _scope.Value.Resolve(parseResult.GetRequiredValue(GetSecretCommand.SecretOption));
            var outPath = parseResult.GetValue(OutOption);
            var environment = _options.Value.Name;
            var version = parseResult.GetValue(GetSecretCommand.VersionOption);

            if (parseResult.GetValue(FileOption) is not null)
            {
                _logger.LogWarning("--file is deprecated and ignored: a file secret has one file.");
            }

            var secret = await _apiClient.GetSecretValueAsync(secretPath, environment, version, ct);
            if (secret.Kind != SecretKind.File || secret.File is not { } file)
            {
                _logger.LogError("{name} is not a file secret, use 'secret get' to read its value.", secretPath);
                return Globals.ExitCodes.InvalidArgument;
            }

            if (!SecretExpiryCheck.Check(_logger, secretPath, secret, parseResult))
            {
                return Globals.ExitCodes.SecretExpired;
            }

            if (outPath == SecretFileTarget.StandardOutput)
            {
                _logger.LogDebug("Writing file {file} of secret {name} to stdout.", file.FileName, secretPath);
                await using var stdout = _environment.OpenStandardOutput();
                await _apiClient.DownloadSecretFileAsync(secret.Uid, environment, version, stdout, ct);
                return Globals.ExitCodes.Success;
            }

            var targetPath = SecretFileTarget.GetOutputPath(file.FileName, outPath, _environment.CurrentDirectory);
            await SecretFileTarget.DownloadAsync(_apiClient, secret.Uid, environment, version, targetPath, ct);

            _logger.LogInformation(
                "Saved file {file} of secret {name} to {path}.",
                file.FileName,
                secretPath,
                targetPath
            );
            return Globals.ExitCodes.Success;
        }
    }
}
