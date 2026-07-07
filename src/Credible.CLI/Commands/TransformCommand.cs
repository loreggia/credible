using System.Net;
using System.Text;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Commands;

public class TransformCommand : Command
{
    private static readonly Option<FileInfo> FileOption = new("--file", "-f")
    {
        Description = "The file to transform",
        Required = true
    };

    private static readonly Option<string> KeepVariablesOption = new("--keep-variables", "-v")
    {
        Description = "If set, will not replace variables/secrets"
    };

    private static readonly Option<FileInfo> OutFileOption = new("--out-file", "-o")
    {
        Description = "If specified, will save the output to this file instead of transforming the file in place"
    };

    private static readonly Option<string> TransformOption = new("--transform", "-t")
    {
        Description = "The UID or name of the transform to execute",
        Required = true
    };

    public TransformCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Transform, Globals.Commands.TransformAlias)
    {
        Description = "Performs file transformations.";

        Add(TransformOption);
        Add(FileOption);
        Add(OutFileOption);
        Add(KeepVariablesOption);

        SetAction(serviceProvider.GetCommandAction<TransformAction>());
    }

    public class TransformAction : AsynchronousCommandLineAction
    {
        private readonly IHttpClientProvider _httpClientProvider;
        private readonly ILogger<TransformAction> _logger;

        public TransformAction(IHttpClientProvider httpClientProvider, ILogger<TransformAction> logger)
        {
            _httpClientProvider = httpClientProvider;
            _logger = logger;
        }

        public override async Task<int> InvokeAsync(ParseResult parseResult, CancellationToken cancellationToken)
        {
            var transform = parseResult.GetRequiredValue(TransformOption);
            var file = parseResult.GetRequiredValue(FileOption);
            var outFile = parseResult.GetValue(OutFileOption);

            if (!file.Exists)
            {
                _logger.LogError("The file {file} does not exist.", file);
                return Globals.ExitCodes.FileNotFound;
            }

            try
            {
                _logger.LogInformation("Executing transform {transform}: '{file}' -> '{outFile}'.", transform, file, outFile);

                var input = await File.ReadAllTextAsync(file.FullName, cancellationToken);

                var client = await _httpClientProvider.Client.Value;

                var request = new ExecuteTransformRequest(transform, input);
                var httpResponse = await client.PostAsJsonAsync($"/api/v1.0/Transforms/{transform}/Execute", request, cancellationToken);

                if (!httpResponse.IsSuccessStatusCode)
                {
                    if (httpResponse.StatusCode == HttpStatusCode.NotFound)
                    {
                        _logger.LogError("The transform {transform} could not be found.", transform);
                        return Globals.ExitCodes.TransformNotFound;
                    }

                    _logger.LogError("The transform {transform} could not be executed: {response}.", transform, httpResponse.ToString());
                    return Globals.ExitCodes.TransformFailed;
                }

                var response = await httpResponse.Content.ReadFromJsonAsync<ExecuteTransformResponse>(cancellationToken: cancellationToken);

                if (response == null || !response.Success)
                {
                    _logger.LogError("The transform {transform} could not be executed: {error}", transform, response?.Output ?? "Empty response");
                    return Globals.ExitCodes.TransformFailed;
                }

                await File.WriteAllTextAsync((outFile ?? file).FullName, response.Output, Encoding.UTF8, cancellationToken);

                _logger.LogInformation("Done.");

                return Globals.ExitCodes.Success;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while executing transform {uid}.", transform);
                return Globals.ExitCodes.UnknownError;
            }
        }
    }
}
