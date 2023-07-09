using System.Net;
using System.Text;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Commands;

public class TransformCommand : Command
{
    public TransformCommand()
        : base(Globals.Commands.Transform, "Performs file transformations.")
    {
        AddAlias(Globals.Commands.TransformAlias);

        AddGlobalOption(new Option<string>("--transform", "The UID or name of the transform to execute").IsRequired().WithAlias("-t"));
        AddGlobalOption(new Option<string>("--file", "The file to transform").IsRequired().WithAlias("-f"));
        AddGlobalOption(new Option<string?>("--out-file", "If specified, will save the output to this file instead of transforming the file in place").WithAlias("-o"));
        AddGlobalOption(new Option<bool>("--keep-variables", "If set, will not replace variables/secrets").WithAlias("-v"));
    }

    public class TransformCommandHandler : ICommandHandler<TransformCommand>
    {
        private readonly IHttpClientProvider _httpClientProvider;
        private readonly ILogger<TransformCommandHandler> _logger;

        public TransformCommandHandler(IHttpClientProvider httpClientProvider, ILogger<TransformCommandHandler> logger)
        {
            _httpClientProvider = httpClientProvider;
            _logger = logger;
        }

        public string File { get; set; } = null!;
        public bool KeepVariables { get; set; }
        public string? OutFile { get; set; }
        public string Transform { get; set; } = null!;

        public async Task<int> InvokeAsync(InvocationContext context)
        {
            if (!System.IO.File.Exists(File))
            {
                _logger.LogError("The file {file} does not exist.", File);
                return Globals.ExitCodes.FileNotFound;
            }

            try
            {
                _logger.LogInformation("Executing transform {transform}: '{file}' -> '{outFile}'.", Transform, File, OutFile);

                var cancellationToken = context.GetCancellationToken();

                var input = await System.IO.File.ReadAllTextAsync(File, cancellationToken);

                var client = await _httpClientProvider.Client.Value;

                var request = new ExecuteTransformRequest(Transform, input);
                var httpResponse = await client.PostAsJsonAsync($"/api/v1.0/Transforms/{Transform}/Execute", request, cancellationToken);

                if (!httpResponse.IsSuccessStatusCode)
                {
                    if (httpResponse.StatusCode == HttpStatusCode.NotFound)
                    {
                        _logger.LogError("The transform {transform} could not be found.", Transform);
                        return Globals.ExitCodes.TransformNotFound;
                    }

                    _logger.LogError("The transform {transform} could not be executed: {response}.", Transform, httpResponse.ToString());
                    return Globals.ExitCodes.TransformFailed;
                }

                var response = await httpResponse.Content.ReadFromJsonAsync<ExecuteTransformResponse>(cancellationToken: cancellationToken);

                if (response == null || !response.Success)
                {
                    _logger.LogError("The transform {transform} could not be executed: {error}", Transform, response?.Output ?? "Empty response");
                    return Globals.ExitCodes.TransformFailed;
                }

                await System.IO.File.WriteAllTextAsync(OutFile ?? File, response.Output, Encoding.UTF8, cancellationToken);

                _logger.LogInformation("Done.");

                return Globals.ExitCodes.Success;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while executing transform {uid}.", Transform);
                return Globals.ExitCodes.UnknownError;
            }
        }
    }
}
