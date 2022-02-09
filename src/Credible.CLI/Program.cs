using System.CommandLine;
using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.Hosting;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using System.Diagnostics;
using Credible.CLI.Commands;
using Credible.CLI.Infrastructure;
using IdentityModel.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using Spectre.Console;

namespace Credible.CLI;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .ConfigureStartupLogger()
            .CreateLogger();

        int result;

        try
        {
            Log.Information("Starting...");

            var parser = BuildCommandLine()
                .UseHost(
                    _ => Host.CreateDefaultBuilder(args),
                    builder => builder
                        .ConfigureServices(ConfigureServices)
                        .UseSerilog()
                        .UseCommandHandlers()

                )
                .UseDefaults()
                .UseHelp(ctx =>
                    ctx.HelpBuilder.CustomizeLayout(_ =>
                        HelpBuilder.Default.GetLayout().Skip(1).Prepend(_ => WriteTitle())))
                .Build();

            result = await parser.InvokeAsync(args);
        }
        catch (CliException ex)
        {
            if (ex.LogMessage)
            {
                Log.Fatal(ex, "Error");
            }

            result = (int)ex.ReturnCode;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Unexpected error");
            result = 1;
        }

        if (Debugger.IsAttached)
        {
            Console.ReadLine();
        }

        return result;
    }

    private static CommandLineBuilder BuildCommandLine()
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

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddOptions<ServerOptions>()
            .BindConfiguration(ServerOptions.Section)
            .ValidateDataAnnotations();
        services.AddOptions<AuthenticationOptions>()
            .BindConfiguration(AuthenticationOptions.Section)
            .ValidateDataAnnotations();

        services.AddSingleton<AuthenticationService>();
        services.AddSingleton<HttpClientProvider>();
    }

    private static LoggerConfiguration ConfigureStartupLogger(this LoggerConfiguration config)
    {
        return config
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
            .Enrich.FromLogContext()
            .WriteTo.Console();
    }

    private static IHostBuilder UseCommandHandlers(this IHostBuilder builder)
    {
        var commands = typeof(Program)
            .Assembly
            .GetTypes()
            .Where(t => t.IsClass && typeof(ICommandHandler).IsAssignableFrom(t))
            .Select(t =>
            {
                var handlerInterface = t.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommandHandler<>));
                return new { HandlerType = t, CommandType = handlerInterface?.GenericTypeArguments[0] };
            })
            .Where(x => x.CommandType != null);

        foreach (var command in commands)
        {
            builder = builder.UseCommandHandler(command.CommandType, command.HandlerType);
        }

        return builder;
    }

    private static IHostBuilder UseSerilog(this IHostBuilder builder)
    {
        return builder.UseSerilog((ctx, config) =>
        {
            config
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Destructure
                    .ByTransforming<HttpResponseMessage>(m => new { m.StatusCode, m.ReasonPhrase, m.Headers, m.RequestMessage?.RequestUri })
                .Destructure
                    .ByTransformingWhere<ProtocolResponse>(x => typeof(ProtocolResponse).IsAssignableFrom(x), r => new { r.HttpStatusCode, r.HttpErrorReason, r.Error, r.ErrorType })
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
        });
    }

    private static void WriteTitle() => AnsiConsole.Write(new FigletText("Credible CLI").Color(Color.Green));
}
