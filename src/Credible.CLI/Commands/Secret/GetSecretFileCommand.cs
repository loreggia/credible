using System.Net;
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

    public class GetSecretFileAction : AsynchronousCommandLineAction
    {
        private readonly IApiClient _apiClient;
        private readonly ILogger<GetSecretFileAction> _logger;

        public GetSecretFileAction(IApiClient apiClient, ILogger<GetSecretFileAction> logger)
        {
            _apiClient = apiClient;
            _logger = logger;
        }

        public override async Task<int> InvokeAsync(ParseResult parseResult, CancellationToken ct)
        {
            var secretPath = parseResult.GetRequiredValue(SetEnvVarCommand.SecretOption);
            var fileName = parseResult.GetValue(FileOption);
            var outPath = parseResult.GetValue(OutOption);

            string? partialPath = null;
            try
            {
                var secretValue = await _apiClient.GetSecretValueAsync(secretPath, ct);
                var secret = secretValue is null ? null : await _apiClient.GetSecretAsync(secretValue.Uid, ct);
                if (secret is null)
                {
                    _logger.LogError("The secret {name} could not be found.", secretPath);
                    return Globals.ExitCodes.SecretNotFound;
                }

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
                    await using var stdout = Console.OpenStandardOutput();
                    await _apiClient.DownloadSecretFileAsync(file.Uid, stdout, ct);
                    return Globals.ExitCodes.Success;
                }

                var targetPath = SecretFileTarget.GetOutputPath(file.Name, outPath, Environment.CurrentDirectory);
                Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);

                // download next to the target first, so a failed download doesn't leave a broken or truncated file
                partialPath = $"{targetPath}.{Guid.NewGuid():N}.partial";
                await using (var stream = new FileStream(partialPath, FileMode.CreateNew, FileAccess.Write))
                {
                    await _apiClient.DownloadSecretFileAsync(file.Uid, stream, ct);
                }
                File.Move(partialPath, targetPath, overwrite: true);

                _logger.LogInformation(
                    "Saved file {file} of secret {name} to {path}.",
                    file.Name,
                    secretPath,
                    targetPath
                );
                return Globals.ExitCodes.Success;
            }
            catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.NotFound)
            {
                DeletePartialFile(partialPath);
                _logger.LogError("The secret {name} could not be found.", secretPath);
                return Globals.ExitCodes.SecretNotFound;
            }
            catch (Exception ex)
            {
                DeletePartialFile(partialPath);
                _logger.LogError("Failed to download the file of secret {name}: {error}", secretPath, ex.Message);
                _logger.LogDebug(ex, "GetSecretFile exception");
                return Globals.ExitCodes.UnknownError;
            }
        }

        private static void DeletePartialFile(string? path)
        {
            if (path is not null && File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
