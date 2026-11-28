using Credible.CLI.Api;

namespace Credible.CLI.Commands.Secret;

public sealed class GetSecretFileCommand : Command
{
    public static readonly Option<string> FileOption = new("--file", "-f")
    {
        Description = "The name of the file to download (can be omitted when the secret has only one file)",
    };

    public static readonly Option<string> OutOption = new("--out", "-o")
    {
        Description =
            "Where to save the file: a file path, a directory (keeps the file's name) or '-' for stdout "
            + "[default: the file's name in the current directory]",
    };

    public GetSecretFileCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.GetSecretFile, "Downloads a file attached to a secret")
    {
        Add(SetEnvVarCommand.SecretOption);
        Add(FileOption);
        Add(OutOption);

        SetAction(serviceProvider.GetCommandAction<GetSecretFileAction>());
    }

    public class GetSecretFileAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<GetSecretFileAction> _logger;

        public GetSecretFileAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            ILogger<GetSecretFileAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var secretPath = parseResult.GetRequiredValue(SetEnvVarCommand.SecretOption);
            var fileName = parseResult.GetValue(FileOption);
            var outPath = parseResult.GetValue(OutOption);

            // files don't depend on the environment (yet), so the secret is looked up without one
            var secretValue = await _apiClient.GetSecretValueAsync(secretPath, null, ct);
            var secret = await _apiClient.GetSecretAsync(secretValue.Uid, ct);

            var file = SecretFileTarget.SelectFile(secret.Files, fileName, out var error);
            if (file is null)
            {
                _logger.LogError("{error}", error);
                return fileName is null && secret.Files.Count > 1
                    ? Globals.ExitCodes.InvalidArgument
                    : Globals.ExitCodes.FileNotFound;
            }

            if (outPath == SecretFileTarget.StandardOutput)
            {
                _logger.LogDebug("Writing file {file} of secret {name} to stdout.", file.Name, secretPath);
                await using var stdout = _environment.OpenStandardOutput();
                await _apiClient.DownloadSecretFileAsync(file.Uid, stdout, ct);
                return Globals.ExitCodes.Success;
            }

            var targetPath = SecretFileTarget.GetOutputPath(file.Name, outPath, _environment.CurrentDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

            // download next to the target first, so a failed download doesn't leave a broken or truncated file
            var partialPath = $"{targetPath}.{Guid.NewGuid():N}.partial";
            try
            {
                await using (var stream = new FileStream(partialPath, FileMode.CreateNew, FileAccess.Write))
                {
                    await _apiClient.DownloadSecretFileAsync(file.Uid, stream, ct);
                }
                File.Move(partialPath, targetPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(partialPath))
                {
                    File.Delete(partialPath);
                }
            }

            _logger.LogInformation("Saved file {file} of secret {name} to {path}.", file.Name, secretPath, targetPath);
            return Globals.ExitCodes.Success;
        }
    }
}
