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
        private readonly IOptions<ScopeOptions> _scope;

        public TransformAction(
            IApiClient apiClient,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<TransformAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _options = options;
            _scope = scope;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.TransformNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken cancellationToken)
        {
            var transform = _scope.Value.ResolveTransform(parseResult.GetRequiredValue(TransformOption));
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

            var exitCode = await TransformFileAsync(
                _apiClient,
                _logger,
                new ExecuteTransformRequest(
                    transform,
                    "",
                    keepVariables,
                    _options.Value.Name,
                    skipRevoked,
                    parseResult.GetValue(SecretExpiryCheck.FailOnExpiredOption)
                ),
                file.FullName,
                (outFile ?? file).FullName,
                cancellationToken
            );
            if (exitCode != Globals.ExitCodes.Success)
            {
                return exitCode;
            }

            _logger.LogInformation("Done.");

            return Globals.ExitCodes.Success;
        }
    }

    /// <summary>
    /// Runs the transform on the input file and writes the output with the input's encoding, line endings and trailing
    /// newline. The warnings and an error are logged.
    /// </summary>
    /// <param name="apiClient">The API client.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="request">The transform's request; its input is replaced with the file's content.</param>
    /// <param name="inputPath">The file to transform.</param>
    /// <param name="outputPath">The file to write.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The exit code: success, or <see cref="Globals.ExitCodes.TransformFailed"/>.</returns>
    public static async Task<int> TransformFileAsync(
        IApiClient apiClient,
        ILogger logger,
        ExecuteTransformRequest request,
        string inputPath,
        string outputPath,
        CancellationToken cancellationToken
    )
    {
        var (input, format) = TextFileFormat.Read(await File.ReadAllBytesAsync(inputPath, cancellationToken));

        var response = await apiClient.ExecuteTransformAsync(request with { Input = input }, cancellationToken);

        foreach (var warning in response.Warnings)
        {
            logger.LogWarning("{warning}", warning);
        }

        if (!response.Success)
        {
            logger.LogError("The transform {transform} failed: {error}", request.UidOrName, response.Output);
            return Globals.ExitCodes.TransformFailed;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        await File.WriteAllBytesAsync(outputPath, format.Write(response.Output), cancellationToken);
        return Globals.ExitCodes.Success;
    }
}
