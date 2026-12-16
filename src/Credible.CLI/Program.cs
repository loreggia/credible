using System.CommandLine.Help;
using Credible.CLI.Actions;
using Credible.CLI.Api;
using Credible.CLI.Commands;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Credible.CLI.Infrastructure.Federation;
using Credible.CLI.Login;
using Credible.CLI.Manifest;
using Credible.CLI.Update;
using Credible.Shared.Transport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Spectre.Console;

namespace Credible.CLI;

public class Program
{
    /// <summary>
    /// The HTTP client of the transport handshake: the server's URL, without authentication.
    /// </summary>
    private const string TransportClientName = "Transport";

    public static async Task<int> Main(string[] args)
    {
        int result;

        try
        {
            var services = new ServiceCollection();

            var configurationManager = new ConfigurationManager();
            // optional: everything can also come from environment variables or the command line
            configurationManager.AddJsonFile("appsettings.json", optional: true);
            configurationManager.AddEnvironmentVariables();

            ConfigureServices(services, configurationManager);

            // disposing flushes the console logger, which writes from a background queue
            await using var serviceProvider = services.BuildServiceProvider(true);

            if (
                OperatingSystem.IsWindows()
                && serviceProvider.GetRequiredService<IInstallation>().ExecutablePath is { } path
            )
            {
                // the executable an update renamed while it ran
                ExecutableReplacer.DeleteReplaced(path);
            }

            result = await InvokeAsync(
                CreateRootCommand(serviceProvider),
                args,
                Console.Error,
                serviceProvider.GetRequiredService<UpdateNotifier>()
            );
        }
        catch (CliException ex)
        {
            result = ex.ExitCode;
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"Unexpected error: {ex.Message}");
            result = Globals.ExitCodes.UnknownError;
        }

        return result;
    }

    /// <summary>
    /// Parses the arguments and runs the command; parse errors are written to <paramref name="error"/>. The
    /// <paramref name="updateNotifier"/> tells after the command when a newer release of the CLI exists.
    /// </summary>
    public static async Task<int> InvokeAsync(
        RootCommand rootCommand,
        string[] args,
        TextWriter error,
        UpdateNotifier? updateNotifier = null
    )
    {
        var parseResult = rootCommand.Parse(args);

        // --help shows the help even when the rest of the command line is incomplete
        if (parseResult.Errors.Count > 0 && parseResult.Action is not CustomHelpAction)
        {
            foreach (var parseError in parseResult.Errors)
            {
                await error.WriteLineAsync(parseError.Message);
            }

            return Globals.ExitCodes.InvalidArgument;
        }

        // run waits for its command after Ctrl+C (which the command gets as well) instead of being cancelled
        var configuration =
            parseResult.CommandResult.Command is RunCommand
                ? new InvocationConfiguration { ProcessTerminationTimeout = null }
                : null;
        return updateNotifier == null
            ? await parseResult.InvokeAsync(configuration)
            : await updateNotifier.RunAsync(parseResult.CommandResult.Command, () =>
                parseResult.InvokeAsync(configuration)
            );
    }

    /// <summary>
    /// Registers the CLI's services; tests replace single services (e.g. <see cref="IApiClient"/>) afterwards.
    /// </summary>
    public static void ConfigureServices(IServiceCollection services, IConfigurationManager configurationManager)
    {
        services.AddSingleton<IConfigurationManager>(configurationManager);
        services.AddSingleton<IConfiguration>(sp => sp.GetRequiredService<IConfigurationManager>());

        services.AddLogging(logging =>
        {
            // the same defaults as appsettings.json, which can override them (and is optional)
            logging
                .SetMinimumLevel(LogLevel.Warning)
                .AddFilter("Credible", LogLevel.Information)
                .AddConfiguration(configurationManager.GetSection("Logging"))
                .AddCustomConsole();
        });

        // the project's credible.json, whose server and environment become configuration before the options are bound
        ManifestConfigurationSource.Insert(configurationManager);
        services.AddSingleton<IManifestProvider, ManifestProvider>();
        // the user's profile (credible login), whose server and environment rank below the manifest's
        ProfileConfigurationSource.Insert(configurationManager);
        services.AddSingleton<IProfileProvider, ProfileProvider>();
        services.AddSingleton<ICredentialStore, CredentialStore>();
        services.AddSingleton<IBrowser, SystemBrowser>();

        services
            .AddOptions<ServerOptions>()
            .Configure<IManifestProvider, IProfileProvider>(
                (_, manifest, profile) =>
                {
                    manifest.Get();
                    profile.Get();
                }
            )
            .BindConfiguration(ServerOptions.Section)
            .Configure(
                (ServerOptions options, IConfiguration configuration) =>
                {
                    if (configuration["services:credible-server:https:0"] is { Length: > 0 } aspireUrl)
                    {
                        options.Url = aspireUrl;
                    }
                }
            );

        services
            .AddOptions<AuthenticationOptions>()
            .BindConfiguration(AuthenticationOptions.Section)
            .Configure(
                (AuthenticationOptions options, IConfiguration configuration) =>
                {
                    // the short variables, below --federated and Credible__Authentication__*
                    if (string.IsNullOrWhiteSpace(options.Federated))
                    {
                        options.Federated = configuration[AuthenticationOptions.FederatedVariable] ?? "";
                    }

                    if (string.IsNullOrWhiteSpace(options.FederatedAudience))
                    {
                        options.FederatedAudience = configuration[AuthenticationOptions.FederatedAudienceVariable]
                            ?? "";
                    }
                }
            );

        services
            .AddOptions<EnvironmentOptions>()
            .Configure(
                (
                    EnvironmentOptions options,
                    IConfiguration configuration,
                    IManifestProvider manifest,
                    IProfileProvider profile,
                    IOptions<ServerOptions> server
                ) =>
                {
                    manifest.Get();
                    profile.Get();

                    // the profile's environment is one of its server's: not used when the server is another one, e.g.
                    // a project's or --server
                    var profileServer = configuration[EnvironmentOptions.ProfileServerKey];
                    var profileEnvironment =
                        string.IsNullOrWhiteSpace(profileServer)
                        || CredentialStore.IsSameServer(profileServer, server.Value.Url)
                            ? configuration[EnvironmentOptions.ProfileKey]
                            : null;

                    options.Name = new[]
                    {
                        configuration[EnvironmentOptions.Key],
                        configuration[EnvironmentOptions.Variable],
                        configuration[EnvironmentOptions.ManifestKey],
                        profileEnvironment,
                    }.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
                }
            );

        services
            .AddOptions<ScopeOptions>()
            .Configure(
                (ScopeOptions options, IConfiguration configuration, IManifestProvider manifest) =>
                {
                    manifest.Get();

                    // '/' counts as set, so it turns off the scope of the manifest
                    options.Folder = new[]
                    {
                        configuration[ScopeOptions.Key],
                        configuration[ScopeOptions.Variable],
                        configuration[ScopeOptions.ManifestKey],
                    }.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
                }
            );

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ClientCredentialsTokenSource>();
        services.AddSingleton<FederatedTokenSource>();
        services.AddSingleton<ICiTokenProvider, GitHubTokenProvider>();
        services.AddSingleton<ICiTokenProvider, GitLabTokenProvider>();
        services.AddSingleton<ICiTokenProvider, BitbucketTokenProvider>();
        services.AddSingleton<ICiTokenProvider, TeamCityTokenProvider>();
        services.AddSingleton<ICiTokenProvider, AzureDevOpsTokenProvider>();
        services
            .AddHttpClient(CiTokenProviders.HttpClientName)
            .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddSingleton<UserTokenSource>();
        services.AddSingleton<IAuthenticationService, AuthenticationService>();
        services.AddSingleton<AuthenticatedMessageHandler>();
        services.AddHttpClient<IAuthenticationApiClient, AuthenticationApiClient>().UseServerUrl();
        // the sensitive values (e.g. secrets) are sealed between the server and the CLI, see TransportProtocol
        services.AddHttpClient(TransportClientName).UseServerUrl();
        services.AddSingleton<ITransportSessionProvider>(sp => new HandshakeTransportSessionProvider(() =>
            sp.GetRequiredService<IHttpClientFactory>().CreateClient(TransportClientName)
        ));
        services.AddTransient<CliTransportHandler>();
        services
            .AddHttpClient<IApiClient, ApiClient>()
            .UseServerUrl()
            .AddHttpMessageHandler<AuthenticatedMessageHandler>()
            .AddHttpMessageHandler<CliTransportHandler>();

        services.AddSingleton<ICliEnvironment, CliEnvironment>();

        // the CLI's own releases, for update and the update hint; redirects are followed by ReleaseSource itself
        services
            .AddHttpClient(ReleaseSource.ClientName)
            .ConfigureHttpClient(client =>
            {
                client.Timeout = TimeSpan.FromMinutes(10);
                client.DefaultRequestHeaders.UserAgent.ParseAdd($"credible-cli/{CliVersion.Current}");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        services.AddSingleton<IReleaseSource, ReleaseSource>();
        services.AddSingleton<IInstallation, Installation>();
        services.AddSingleton<IUpdateState, UpdateState>();
        services.AddSingleton<UpdateNotifier>();
        services.AddSingleton<IProcessRunner, ProcessRunner>();

        services.AddSingleton<GetSecretCommand.GetSecretAction>();
        services.AddSingleton<GetSecretFileCommand.GetSecretFileAction>();
        services.AddSingleton<SecretVersionsCommand.SecretVersionsAction>();
        services.AddSingleton<SetSecretCommand.SetSecretAction>();
        services.AddSingleton<SecretChangeCommands.DeleteSecretAction>();
        services.AddSingleton<SecretChangeCommands.RevokeSecretAction>();
        services.AddSingleton<SecretChangeCommands.UnrevokeSecretAction>();
        services.AddSingleton<SecretChangeCommands.RenameSecretAction>();
        services.AddSingleton<SecretChangeCommands.MoveSecretAction>();
        services.AddSingleton<FolderChangeCommands.CreateFolderAction>();
        services.AddSingleton<FolderChangeCommands.DeleteFolderAction>();
        services.AddSingleton<FolderChangeCommands.RenameFolderAction>();
        services.AddSingleton<FolderChangeCommands.MoveFolderAction>();
        services.AddSingleton<TestConnectionCommand.TestConnectionAction>();
        services.AddSingleton<LoginCommand.LoginAction>();
        services.AddSingleton<LogoutCommand.LogoutAction>();
        services.AddSingleton<WhoamiCommand.WhoamiAction>();
        services.AddSingleton<TransformCommand.TransformAction>();
        services.AddSingleton<ListCommands.ListEnvironmentsAction>();
        services.AddSingleton<ListCommands.ListFoldersAction>();
        services.AddSingleton<ListCommands.ListSecretsAction>();
        services.AddSingleton<ListCommands.ListTransformsAction>();
        services.AddSingleton<SearchCommand.SearchAction>();
        services.AddSingleton<RunCommand.RunAction>();
        services.AddSingleton<ExportCommand.ExportAction>();
        services.AddSingleton<PullCommand.PullAction>();
        services.AddSingleton<UpdateCommand.UpdateAction>();
    }

    public static RootCommand CreateRootCommand(IServiceProvider serviceProvider)
    {
        var rootCommand = new RootCommand("Credible CLI")
        {
            new RunCommand(serviceProvider),
            new ExportCommand(serviceProvider),
            new PullCommand(serviceProvider),
            new SecretCommand(serviceProvider),
            new FolderCommand(serviceProvider),
            new EnvironmentCommand(serviceProvider),
            new TransformCommand(serviceProvider),
            new SearchCommand(serviceProvider),
            new LoginCommand(serviceProvider),
            new LogoutCommand(serviceProvider),
            new WhoamiCommand(serviceProvider),
            new TestConnectionCommand(serviceProvider),
            new UpdateCommand(serviceProvider),
            new VerboseOption(serviceProvider),
            new ServerOption(serviceProvider),
            new EnvironmentOption(serviceProvider),
            new ClientIdOption(serviceProvider),
            new ClientKeyOption(serviceProvider),
            new FederatedOption(serviceProvider),
            new FederatedAudienceOption(serviceProvider),
            new FederatedServiceConnectionOption(serviceProvider),
            new ManifestOption(serviceProvider),
            new ScopeOption(serviceProvider),
            new ProfileOption(serviceProvider),
        };

        rootCommand.SetAction(_ =>
        {
            Banner.Write(AnsiConsole.Console);
            Console.WriteLine("Pass --help for usage information.");
        });

        // customize help
        foreach (var helpOption in rootCommand.Options.OfType<HelpOption>())
        {
            helpOption.Action = new CustomHelpAction((HelpAction)helpOption.Action!);
        }

        return rootCommand;
    }
}

public static class Extensions
{
    public static IHttpClientBuilder UseServerUrl(this IHttpClientBuilder builder)
    {
        return builder.ConfigureHttpClient(
            (sp, client) =>
            {
                var serverUrl = sp.GetRequiredService<IOptions<ServerOptions>>().Value.Url;
                if (
                    !Uri.TryCreate(serverUrl, UriKind.Absolute, out var baseAddress)
                    || (baseAddress.Scheme != Uri.UriSchemeHttps && baseAddress.Scheme != Uri.UriSchemeHttp)
                )
                {
                    throw new CliException(
                        Globals.ExitCodes.InvalidArgument,
                        logMessage: true,
                        string.IsNullOrEmpty(serverUrl)
                            ? $"No server URL: pass {Globals.GlobalOptions.Server}, set Credible__Server__Url, add "
                                + $"\"server\" to {ProjectManifest.FileName}, or run `credible {Globals.Commands.Login} "
                                + $"{Globals.GlobalOptions.Server} <url>`."
                            : $"The server URL '{serverUrl}' is not an http(s) URL, e.g. https://credible.example.com."
                    );
                }

                client.BaseAddress = baseAddress;
            }
        );
    }
}
