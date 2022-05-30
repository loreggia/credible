namespace Credible.CLI.Commands.Transform;

public class TransformJsonCommand : Command
{
    public TransformJsonCommand()
        : base("json", "Transform a JSON file")
    {
    }

    public class TransformJsonCommandHandler : ICommandHandler<TransformJsonCommand>
    {
        private readonly ILogger<TransformJsonCommandHandler> _logger;

        public TransformJsonCommandHandler(ILogger<TransformJsonCommandHandler> logger)
        {
            _logger = logger;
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

            var content = System.IO.File.ReadAllTextAsync(File, context.GetCancellationToken());

            return Task.FromResult(Globals.ExitCodes.Success);
        }
    }
}
