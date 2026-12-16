using Credible.CLI.Api;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Credible.CLI.Manifest;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Commands;

/// <summary>
/// Writes the files of the project's <c>credible.json</c> and runs its transforms, e.g. for a deployment or the first
/// setup of a checkout.
/// </summary>
public sealed class PullCommand : Command
{
    public static readonly Option<bool> DryRunOption = new("--dry-run")
    {
        Description = "List what would be written, without reading secrets or writing files",
    };

    public PullCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.Pull,
            $"Writes the files of {ProjectManifest.FileName}'s file secrets and runs its transforms"
        )
    {
        Add(DryRunOption);
        Add(SecretExpiryCheck.FailOnExpiredOption);

        SetAction(serviceProvider.GetCommandAction<PullAction>());
    }

    public class PullAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ILogger<PullAction> _logger;
        private readonly IManifestProvider _manifestProvider;
        private readonly IOptions<EnvironmentOptions> _options;
        private readonly IOptions<ScopeOptions> _scope;

        public PullAction(
            IApiClient apiClient,
            IManifestProvider manifestProvider,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<PullAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _manifestProvider = manifestProvider;
            _options = options;
            _scope = scope;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var manifest = _manifestProvider.Get();
            if (manifest == null)
            {
                _logger.LogError(
                    "There is no {manifest} in the current directory or its parents; pass {option}.",
                    ProjectManifest.FileName,
                    Globals.GlobalOptions.Manifest
                );
                return Globals.ExitCodes.InvalidArgument;
            }

            var files = manifest.Content.Files;
            var transforms = manifest.Content.Transforms;
            if (files.Count == 0 && transforms.Count == 0)
            {
                _logger.LogWarning("{manifest} has no files or transforms.", manifest.Path);
                return Globals.ExitCodes.Success;
            }

            var environment = _options.Value.Name;
            var dryRun = parseResult.GetValue(DryRunOption);

            foreach (var (secretPath, filePath) in files.Select(f => (_scope.Value.Resolve(f.Secret), f.Path)))
            {
                var path = manifest.Resolve(filePath);
                if (dryRun)
                {
                    _logger.LogInformation("Would write {path} from the file secret {secret}.", path, secretPath);
                    continue;
                }

                var secret = await _apiClient.GetSecretValueAsync(secretPath, environment, null, ct);
                if (secret.Kind != SecretKind.File)
                {
                    _logger.LogError(
                        "{secret} is not a file secret; add it to the env of {manifest} instead.",
                        secretPath,
                        ProjectManifest.FileName
                    );
                    return Globals.ExitCodes.InvalidArgument;
                }

                if (!SecretExpiryCheck.Check(_logger, secretPath, secret, parseResult))
                {
                    return Globals.ExitCodes.SecretExpired;
                }

                await SecretFileTarget.DownloadAsync(_apiClient, secret.Uid, environment, null, path, ct);
                _logger.LogInformation("Wrote {path} from {secret}.", path, secretPath);
            }

            foreach (var transform in transforms)
            {
                var transformPath = _scope.Value.ResolveTransform(transform.Transform);
                var output = manifest.Resolve(transform.File);
                var input = manifest.Resolve(transform.Source ?? transform.File);
                if (dryRun)
                {
                    _logger.LogInformation(
                        "Would write {output} with the transform {transform} of {input}.",
                        output,
                        transformPath,
                        input
                    );
                    continue;
                }

                if (!File.Exists(input))
                {
                    _logger.LogError(
                        "The file {file} of the transform {transform} does not exist.",
                        input,
                        transformPath
                    );
                    return Globals.ExitCodes.FileNotFound;
                }

                var request = new ExecuteTransformRequest(
                    transformPath,
                    "",
                    Environment: environment,
                    FailOnExpired: parseResult.GetValue(SecretExpiryCheck.FailOnExpiredOption)
                );
                int exitCode;
                try
                {
                    exitCode = await TransformCommand.TransformFileAsync(
                        _apiClient,
                        _logger,
                        request,
                        input,
                        output,
                        ct
                    );
                }
                catch (ApiRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    _logger.LogError("{error}", ex.Message);
                    return Globals.ExitCodes.TransformNotFound;
                }

                if (exitCode != Globals.ExitCodes.Success)
                {
                    return exitCode;
                }

                _logger.LogInformation("Wrote {output} with {transform}.", output, transformPath);
            }

            return Globals.ExitCodes.Success;
        }
    }
}
