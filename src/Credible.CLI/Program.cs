using System.CommandLine.Builder;
using System.CommandLine.Help;
using System.CommandLine.Hosting;
using System.CommandLine.IO;
using System.CommandLine.Parsing;
using Credible.CLI.Commands;
using Credible.CLI.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Spectre.Console;

namespace Credible.CLI;

public class Program
{
    public static async Task<int> Main(string[] args)
    {
        int result;

        try
        {
            var parser = BuildCommandLine()
                .UseHost(
                    _ => Host.CreateDefaultBuilder(args),
                    builder => builder
                        .ConfigureServices(ConfigureServices)
                        .UseCommandHandlers()
                )
                .AddMiddleware(ctx =>
                {
                    var logger = ctx.GetHost().Services.GetRequiredService<ILogger<Program>>();
                    logger.LogDebug("Executing command: {command}", ctx.ParseResult.Diagram());
                })
                .UseDefaults()
                .UseExceptionHandler((ex, ctx) =>
                {
                    switch (ex)
                    {
                        case CommandLineConfigurationException clcEx:
                            ctx.Console.Error.WriteLine($"Error: {clcEx.Message}");
                            break;

                        case CliException cliEx:
                            if (cliEx.LogMessage)
                            {
                                ctx.Console.Error.WriteLine($"Error: {cliEx.Message}");
                            }

                            ctx.ExitCode = cliEx.ExitCode;
                            break;

                        default:
                            ctx.Console.Error.WriteLine($"Unknown error: {ex}");
                            break;
                    }
                }, Globals.ExitCodes.UnknownError)
                .UseHelp(ctx =>
                    ctx.HelpBuilder.CustomizeLayout(_ =>
                        HelpBuilder.Default.GetLayout().Skip(1).Prepend(_ => WriteTitle())))
                .Build();

            result = await parser.InvokeAsync(args);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Unexpected error: {ex}");
            result = 1;
        }

        //if (Debugger.IsAttached)
        //{
        //    Console.ReadLine();
        //}

        return result;
    }

    private static CommandLineBuilder BuildCommandLine()
    {
        var root = new RootCommand("Credible CLI")
        {
            new SecretCommand(),
            new TransformCommand(),
            new TestConnectionCommand()
        };
        root.SetHandler<ILogger<Program>>(RootCommandHandler);
        root.AddGlobalOption(VerboseOption.Instance);
        root.AddGlobalOption(ServerOption.Instance);
        root.AddGlobalOption(ClientIdOption.Instance);
        root.AddGlobalOption(ClientSecretOption.Instance);

        return new CommandLineBuilder(root);
    }

    private static void ConfigureServices(HostBuilderContext ctx, IServiceCollection services)
    {
        services.AddLogging(logging => logging.AddSimpleConsole(console => console.SingleLine = true));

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

    private static void RootCommandHandler(ILogger<Program> logger)
    {
        WriteTitle();
        logger.LogInformation("Pass --help for usage information.");
    }

    private static void WriteTitle() => AnsiConsole.Write(new FigletText("Credible CLI").Color(Color.Green));
}
