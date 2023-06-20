namespace Credible.CLI.Commands.Transform;

public class TransformTextCommand : Command
{
    public TransformTextCommand()
        : base("text", "Generic text file transformation")
    {
    }

    public class TransformTextCommandHandler : ICommandHandler<TransformTextCommand>
    {
        private readonly IHttpClientProvider _httpClientProvider;
        private readonly ILogger _logger;

        public TransformTextCommandHandler(IHttpClientProvider httpClientProvider, ILogger<TransformTextCommandHandler> logger)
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

            var client = await _httpClientProvider.Client.Value;

            return Globals.ExitCodes.Success;
        }
    }
}
