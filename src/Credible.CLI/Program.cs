using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.Hosting;
using System.CommandLine.Parsing;
using System.Diagnostics;
using Credible.CLI.Commands;
using Credible.CLI.Configuration;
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
            var parser = BuildCommandLine()
                .UseHost(
                    _ => Host.CreateDefaultBuilder(args),
                    builder => builder
                        .ConfigureServices(ConfigureServices)
                        .UseSerilog()
                        .UseCommandHandlers()
                )
                .UseDefaults()
                .UseExceptionHandler((ex, ctx) =>
                {
                    switch (ex)
                    {
                        case CommandLineConfigurationException clcEx:
                            Log.Fatal("Error: {error}", clcEx.Message);
                            break;

                        case CliException cliEx:
                            if (cliEx.LogMessage)
                            {
                                Log.Fatal(cliEx, "Error.");
                            }

                            ctx.ExitCode = (int)cliEx.ExitCode;
                            break;

                        default:
                            Log.Fatal(ex, "Unknown error.");
                            break;
                    }
                }, (int)ExitCode.UnknownError)
                .UseHelp(ctx =>
                    ctx.HelpBuilder.CustomizeLayout(_ =>
                        HelpBuilder.Default.GetLayout().Skip(1).Prepend(_ => WriteTitle())))
                .Build();

            result = await parser.InvokeAsync(args);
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
            new SecretsCommand(),
            new TransformsCommand(),
            new TestConnectionCommand()
        };
        root.SetHandler(RootCommandHandler);
        root.AddGlobalOption(VerboseOption.Instance);
        root.AddGlobalOption(ServerOption.Instance);
        root.AddGlobalOption(ClientIdOption.Instance);
        root.AddGlobalOption(ClientSecretOption.Instance);

        return new CommandLineBuilder(root);
    }

    private static void ConfigureServices(HostBuilderContext ctx, IServiceCollection services)
    {
        services.AddOptions<ServerOptions>()
            .BindConfiguration(ServerOptions.Section)
            .PostConfigure(options =>
            {
                var optionUrl = ctx.GetInvocationContext().ParseResult.GetValueForOption(ServerOption.Instance);
                if (!string.IsNullOrEmpty(optionUrl))
                {
                    if (!Uri.TryCreate(optionUrl, UriKind.Absolute, out var uri))
                    {
                        throw new CommandLineConfigurationException($"Invalid server URL '{optionUrl}'");
                    }
                    options.Url = uri.ToString();
                }
            })
            .ValidateDataAnnotations();
        services.AddOptions<AuthenticationOptions>()
            .BindConfiguration(AuthenticationOptions.Section)
            .PostConfigure(options =>
            {
                var parseResult = ctx.GetInvocationContext().ParseResult;
                var clientId = parseResult.GetValueForOption(ClientIdOption.Instance);
                if (!string.IsNullOrEmpty(clientId))
                {
                    options.ClientId = clientId;
                }

                var clientSecret = parseResult.GetValueForOption(ClientSecretOption.Instance);
                if (!string.IsNullOrEmpty(clientSecret))
                {
                    options.ClientSecret = clientSecret;
                }
            })
            .ValidateDataAnnotations();

        services.AddSingleton<IAuthenticationService, AuthenticationService>();
        services.AddSingleton<IHttpClientProvider, HttpClientProvider>();
    }

    private static LoggerConfiguration ConfigureStartupLogger(this LoggerConfiguration config)
    {
        return config
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.Console();
    }

    private static void RootCommandHandler()
    {
        WriteTitle();
        Log.Information("Pass --help for usage information.");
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
                .MinimumLevel.Override("System", LogEventLevel.Warning)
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
                .GetValueForOption(VerboseOption.Instance);

            if (verbose)
            {
                config.MinimumLevel.Debug();
                config.MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information);
            }
        }, true);
    }

    private static void WriteTitle() => AnsiConsole.Write(new FigletText("Credible CLI").Color(Color.Green));
}
