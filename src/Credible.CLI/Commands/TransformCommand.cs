using Credible.CLI.Commands.Transform;

namespace Credible.CLI.Commands;

public class TransformCommand : Command
{
    public TransformCommand()
        : base(Globals.Commands.Transform, "Generic file transformation. Use the specialized subcommands for i.e. JSON or ENV files")
    {
        AddAlias(Globals.Commands.TransformAlias);

        AddCommand(new TransformJsonCommand());
        AddCommand(new TransformEnvCommand());

        AddOption(new Option<string>("--file", "The file to transform").IsRequired().WithAlias("-f"));
        AddOption(new Option<string?>("--out-file", "If specified, will save the output to this file instead of transforming the file in place").WithAlias("-o"));
    }

    public class TransformCommandHandler : CommandHandler<TransformCommand>
    {
        private readonly ILogger<TransformCommandHandler> _logger;

        public TransformCommandHandler(ILogger<TransformCommandHandler> logger)
        {
            _logger = logger;
        }

        public string File { get; set; } = null!;
        public string? OutFile { get; set; }

        protected override async Task<ExitCode> InvokeCommandAsync(InvocationContext context)
        {
            if (!System.IO.File.Exists(File))
            {
                _logger.LogError("The file {file} does not exist.", File);
                return ExitCode.FileNotFound;
            }

            return ExitCode.Success;
        }
    }
}
