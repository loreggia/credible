using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.Hosting;
using System.CommandLine.Parsing;
using Credible.CLI;
using Credible.CLI.Commands;
using Credible.CLI.Commands.Secrets;
using Credible.CLI.Infrastructure;
using IdentityModel.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Spectre.Console;

CreateBootstrapLogger();

try
{
    Log.Information("Starting...");

    var parser = BuildCommandLine()
        .UseHost(
            _ => Host.CreateDefaultBuilder(args),
            builder => builder
                .ConfigureServices(ConfigureServices)
                .UseSerilog((ctx, config) =>
                {
                    config
                        .MinimumLevel.Information()
                        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                        .Enrich.FromLogContext()
                        .Destructure.ByTransforming<HttpResponseMessage>(m => new { m.StatusCode, m.ReasonPhrase, m.Headers, m.RequestMessage?.RequestUri })
                        .Destructure.ByTransformingWhere<ProtocolResponse>(x => typeof(ProtocolResponse).IsAssignableFrom(x), r => new { r.HttpStatusCode, r.HttpErrorReason, r.Error, r.ErrorType })
                        .WriteTo.Console()
                        .WriteTo.File(new CompactJsonFormatter(), "logs/Credible.CLI.log");

                    var verbose = ctx
                        .GetInvocationContext()
                        .ParseResult
                        .FindResultFor(VerboseOption.Instance)
                        ?.GetValueOrDefault<bool>();

                    if (verbose == true)
                    {
                        config.MinimumLevel.Debug();
                        config.MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information);
                    }
                })
                .UseCommandHandler<SetEnvVarCommand, SetEnvVarCommand.CommandHandler>()
                .UseCommandHandler<TestConnectionCommand, TestConnectionCommand.CommandHandler>()
        )
        .UseDefaults()
        .UseHelp(ctx =>
            ctx.HelpBuilder.CustomizeLayout(_ => HelpBuilder.Default.GetLayout().Skip(1).Prepend(_ => WriteTitle())))
        .Build();

    return await parser.InvokeAsync(args);
}
catch (Exception ex)
{
    Log.Fatal(ex, "Unexpected error");
    return 1;
}

static void ConfigureServices(IServiceCollection services)
{
    services.AddOptions<ServerOptions>()
        .BindConfiguration(ServerOptions.Section)
        .ValidateDataAnnotations();

    services.AddSingleton<AuthenticationService>();
    services.AddSingleton<HttpClientProvider>();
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

static void CreateBootstrapLogger()
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .CreateLogger();
}
