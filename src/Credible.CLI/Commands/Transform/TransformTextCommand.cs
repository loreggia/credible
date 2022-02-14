namespace Credible.CLI.Commands.Transform;

public class TransformTextCommand : Command
{
    public TransformTextCommand()
        : base("text", "Generic text file transformation")
    {
    }

    public class TransformTextCommandHandler : ICommandHandler<TransformTextCommand>
    {
        private readonly ILogger _logger;

        public TransformTextCommandHandler(ILogger<TransformTextCommandHandler> logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public string File { get; set; } = null!;
        public string? OutFile { get; set; }

        public Task<int> InvokeAsync(InvocationContext context)
        {
            if (!System.IO.File.Exists(File))
            {
                _logger.LogError("The file {file} does not exist.", File);
                return Task.FromResult(Globals.ExitCodes.FileNotFound);
            }

            return Task.FromResult(Globals.ExitCodes.Success);
        }
    }
}
