namespace Credible.CLI.Commands.Transform;

public class TransformEnvCommand : Command
{
    public TransformEnvCommand()
        : base("env", "Transform a .env file")
    {
    }

    public class TransformEnvCommandHandler : ICommandHandler<TransformJsonCommand>
    {
        private readonly ILogger<TransformEnvCommandHandler> _logger;

        public TransformEnvCommandHandler(ILogger<TransformEnvCommandHandler> logger)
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

            return Task.FromResult(Globals.ExitCodes.Success);
        }
    }
}
