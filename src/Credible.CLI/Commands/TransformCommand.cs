using System.Net;
using System.Text;
using Credible.CLI.Commands.Transform;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Commands;

public class TransformCommand : Command
{
    public TransformCommand()
        : base(Globals.Commands.Transform, "Performs file transformations.")
    {
        AddAlias(Globals.Commands.TransformAlias);

        AddCommand(new TransformTextCommand());
        AddCommand(new TransformJsonCommand());
        AddCommand(new TransformEnvCommand());

        AddGlobalOption(new Option<string>("--transform", "The UID of the transform to execute").IsRequired().WithAlias("-t"));
        AddGlobalOption(new Option<string>("--file", "The file to transform").IsRequired().WithAlias("-f"));
        AddGlobalOption(new Option<string?>("--out-file", "If specified, will save the output to this file instead of transforming the file in place").WithAlias("-o"));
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
                var cancellationToken = context.GetCancellationToken();

                var input = await System.IO.File.ReadAllTextAsync(File, cancellationToken);

                var client = await _httpClientProvider.Client.Value;

                var request = new ExecuteTransformRequest(Transform, input);
                var httpResponse = await client.PostAsJsonAsync($"/api/v1.0/Transforms/{Transform}/Execute", request, cancellationToken);

                if (!httpResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("The transform {transform} could not be executed: {statusCode} - {error}.", Transform, httpResponse.StatusCode, httpResponse.ReasonPhrase);
                    if (httpResponse.StatusCode == HttpStatusCode.NotFound)
                    {
                        return Globals.ExitCodes.TransformNotFound;
                    }
                    return Globals.ExitCodes.TransformFailed;
                }

                var response = await httpResponse.Content.ReadFromJsonAsync<ExecuteTransformResponse>(cancellationToken: cancellationToken);

                if (response == null)
                {
                    _logger.LogError("The transform {transform} could not be found.", Transform);
                    return Globals.ExitCodes.TransformNotFound;
                }

                await System.IO.File.WriteAllTextAsync(OutFile ?? File, response.Output, Encoding.UTF8, cancellationToken);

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
