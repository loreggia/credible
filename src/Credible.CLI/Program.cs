using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.Hosting;
using System.CommandLine.Parsing;
using Credible.CLI;
using Credible.CLI.Commands;
using Credible.CLI.Commands.Secrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Spectre.Console;

var parser = BuildCommandLine()
    .UseHost(
        _ => Host.CreateDefaultBuilder(args),
        builder => builder
            .ConfigureLogging((ctx, logging) =>
            {
                var verbose = ctx.GetInvocationContext().ParseResult.FindResultFor(VerboseOption.Instance)?.GetValueOrDefault<bool>();
                if (verbose != true)
                {
                    logging.SetMinimumLevel(LogLevel.Warning);
                }
            })
          .ConfigureServices(ConfigureServices)
          .UseCommandHandler<SetEnvVarCommand, SetEnvVarCommand.CommandHandler>()
          .UseCommandHandler<TestConnectionCommand, TestConnectionCommand.CommandHandler>()
        )
    .UseDefaults()
    .UseHelp(ctx => ctx.HelpBuilder.CustomizeLayout(_ => HelpBuilder.Default.GetLayout().Skip(1).Prepend(_ => WriteTitle())))
    .Build();

return await parser.InvokeAsync(args);

static void ConfigureServices(IServiceCollection services)
{
    services.AddOptions<ServerOptions>()
        .BindConfiguration(ServerOptions.Section)
        .ValidateDataAnnotations();
}

static CommandLineBuilder BuildCommandLine()
{
    var root = new RootCommand("Credible CLI")
    {
        new TransformsCommand(),
        new SecretsCommand(),
        new TestConnectionCommand()
    };
    root.SetHandler(WriteTitle);
    root.AddGlobalOption(VerboseOption.Instance);
    return new CommandLineBuilder(root);
}

static void WriteTitle() => AnsiConsole.Write(new FigletText("Credible CLI").Color(Color.Green));
