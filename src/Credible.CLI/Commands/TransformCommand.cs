using Credible.CLI.Api;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Commands;

public class TransformCommand : Command
{
    private static readonly Option<FileInfo> FileOption = new("--file", "-f")
    {
        Description = "The file to transform",
        Required = true,
    };

    private static readonly Option<bool> KeepVariablesOption = new("--keep-variables", "-k")
    {
        Description = "If set, secret placeholders like ${secret:Folder/Name} are not replaced",
    };

    private static readonly Option<bool> SkipRevokedOption = new("--skip-revoked")
    {
        Description =
            "If set, placeholders of revoked secrets are left as they are, with a warning, instead of failing the transform",
    };

    private static readonly Option<FileInfo> OutFileOption = new("--out-file", "-o")
    {
        Description = "If specified, will save the output to this file instead of transforming the file in place",
    };

    private static readonly Option<string> TransformOption = new("--transform", "-t")
    {
        Description = "The path (e.g. 'Folder/Name') or UID of the transform to execute",
        Required = true,
    };

    public TransformCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Transform, "Performs file transformations.")
    {
        Aliases.Add(Globals.Commands.TransformAlias);

        Add(TransformOption);
        Add(FileOption);
        Add(OutFileOption);
        Add(KeepVariablesOption);
        Add(SkipRevokedOption);
        Add(SecretExpiryCheck.FailOnExpiredOption);

        Add(ListCommands.Transforms(serviceProvider));

        SetAction(serviceProvider.GetCommandAction<TransformAction>());
    }

    public class TransformAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ILogger<TransformAction> _logger;
        private readonly IOptions<EnvironmentOptions> _options;

        public TransformAction(
            IApiClient apiClient,
            IOptions<EnvironmentOptions> options,
            ILogger<TransformAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _options = options;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.TransformNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken cancellationToken)
        {
            var transform = parseResult.GetRequiredValue(TransformOption);
            var file = parseResult.GetRequiredValue(FileOption);
            var outFile = parseResult.GetValue(OutFileOption);
            var keepVariables = parseResult.GetValue(KeepVariablesOption);
            var skipRevoked = parseResult.GetValue(SkipRevokedOption);

            if (!file.Exists)
            {
                _logger.LogError("The file {file} does not exist.", file);
                return Globals.ExitCodes.FileNotFound;
            }

            _logger.LogInformation(
                "Executing transform {transform}: '{file}' -> '{outFile}'.",
                transform,
                file,
                outFile ?? file
            );

            // the output is written with the input's encoding, line endings and trailing newline
            var (input, format) = TextFileFormat.Read(await File.ReadAllBytesAsync(file.FullName, cancellationToken));

            var request = new ExecuteTransformRequest(
                transform,
                input,
                keepVariables,
                _options.Value.Name,
                skipRevoked,
                parseResult.GetValue(SecretExpiryCheck.FailOnExpiredOption)
            );
            var response = await _apiClient.ExecuteTransformAsync(request, cancellationToken);

            foreach (var warning in response.Warnings)
            {
                _logger.LogWarning("{warning}", warning);
            }

            if (!response.Success)
            {
                _logger.LogError("The transform {transform} failed: {error}", transform, response.Output);
                return Globals.ExitCodes.TransformFailed;
            }

            await File.WriteAllBytesAsync((outFile ?? file).FullName, format.Write(response.Output), cancellationToken);

            _logger.LogInformation("Done.");

            return Globals.ExitCodes.Success;
        }
    }
}
