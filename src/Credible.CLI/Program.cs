using System.CommandLine.Help;
using Credible.CLI.Actions;
using Credible.CLI.Api;
using Credible.CLI.Commands;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Console;
using Spectre.Console;

namespace Credible.CLI;

public class Program
{
    public static async Task<int> Main(string[] args)
    {
        int result;

        try
        {
            var services = new ServiceCollection();

            var configurationManager = new ConfigurationManager();
            configurationManager.AddJsonFile("appsettings.json");
            configurationManager.AddEnvironmentVariables();
            services.AddSingleton<IConfigurationManager>(configurationManager);
            services.AddSingleton<IConfiguration>(sp => sp.GetRequiredService<IConfigurationManager>());

            services.AddLogging(logging =>
            {
                logging.AddConfiguration(configurationManager.GetSection("Logging"))
                    .AddCustomConsole();
            });

            services.AddOptions<ServerOptions>()
                .BindConfiguration(ServerOptions.Section)
                .Configure((ServerOptions options, IConfiguration configuration) =>
                {
                    if (configuration["services:credible-server:https:0"] is { Length: > 0 } aspireUrl)
                    {
                        options.Url = aspireUrl;
                    }
                });

            services.AddOptions<AuthenticationOptions>()
                .BindConfiguration(AuthenticationOptions.Section);

            services.AddSingleton<IAuthenticationService, AuthenticationService>();
            services.AddSingleton<AuthenticatedMessageHandler>();
            services.AddHttpClient<IAuthenticationApiClient, AuthenticationApiClient>()
                .UseServerUrl();
            services.AddHttpClient<IApiClient, ApiClient>()
                .UseServerUrl()
                .AddHttpMessageHandler<AuthenticatedMessageHandler>();

            services.AddSingleton<SetEnvVarCommand.SetEnvVarAction>();
            services.AddSingleton<TestConnectionCommand.TestConnectionAction>();
            services.AddSingleton<TransformCommand.TransformAction>();

            var serviceProvider = services.BuildServiceProvider(true);

            var rootCommand = new RootCommand("Credible CLI")
            {
                new SecretCommand(serviceProvider),
                new TransformCommand(serviceProvider),
                new TestConnectionCommand(serviceProvider),
                new VerboseOption(),
                new ServerOption(serviceProvider),
                new ClientIdOption(serviceProvider),
                new ClientSecretOption(serviceProvider)
            };

            rootCommand.SetAction(_ =>
            {
                AnsiConsole.Write(new FigletText("Credible CLI").Color(Color.Green));
                Console.WriteLine("Pass --help for usage information.");
            });

            // customize help
            foreach (var helpOption in rootCommand.Options.OfType<HelpOption>())
            {
                helpOption.Action = new CustomHelpAction((HelpAction)helpOption.Action!);
            }

            var parseResult = rootCommand.Parse(args);

            if (parseResult.Errors.Count > 0)
            {
                foreach (var parseError in parseResult.Errors)
                {
                    await Console.Error.WriteLineAsync(parseError.Message);
                }

                return Globals.ExitCodes.InvalidArgument;
            }

            result = await parseResult.InvokeAsync();
        }
        catch (CliException ex)
        {
            result = ex.ExitCode;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Unexpected error: {ex.Message}");
            result = Globals.ExitCodes.UnknownError;
        }

        //if (Debugger.IsAttached)
        //{
        //    Console.ReadLine();
        //}

        return result;
    }
}

internal static class Extensions
{
    public static IHttpClientBuilder UseServerUrl(this IHttpClientBuilder builder)
    {
        return builder.ConfigureHttpClient((sp, client) =>
        {
            var serverUrl = sp.GetRequiredService<IOptions<ServerOptions>>().Value.Url;
            if (!string.IsNullOrEmpty(serverUrl))
            {
                client.BaseAddress = new Uri(serverUrl);
            }
        });
    }
}
