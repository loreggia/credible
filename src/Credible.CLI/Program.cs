using System.CommandLine.Help;
using Credible.CLI.Actions;
using Credible.CLI.Commands;
using Credible.CLI.Configuration;
using Microsoft.Extensions.DependencyInjection;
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

            services.AddLogging(logging => logging.AddSimpleConsole(console => console.SingleLine = true));

            services.AddOptions<ServerOptions>()
                .BindConfiguration(ServerOptions.Section)
                .ValidateDataAnnotations();

            services.AddOptions<AuthenticationOptions>()
                .BindConfiguration(AuthenticationOptions.Section)
                .ValidateDataAnnotations();

            services.AddSingleton<IAuthenticationService, AuthenticationService>();
            services.AddSingleton<IHttpClientProvider, HttpClientProvider>();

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
        catch (Exception ex)
        {
            Console.WriteLine($"Unexpected error: {ex}");
            result = Globals.ExitCodes.UnknownError;
        }

        //if (Debugger.IsAttached)
        //{
        //    Console.ReadLine();
        //}

        return result;
    }
}
