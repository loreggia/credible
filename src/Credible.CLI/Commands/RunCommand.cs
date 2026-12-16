using Credible.CLI.Api;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Credible.CLI.Manifest;

namespace Credible.CLI.Commands;

/// <summary>
/// Runs a command with the secrets of the project's <c>credible.json</c> and of <c>--env</c> in its environment, e.g.
/// <c>credible run -- dotnet run</c>, and returns the command's exit code.
/// </summary>
public sealed class RunCommand : Command
{
    public static readonly Argument<string[]> CommandArgument = new("command")
    {
        Description = "The command and its arguments, after '--', e.g. 'credible run -- npm run dev'",
        Arity = ArgumentArity.OneOrMore,
    };

    public RunCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.Run,
            $"Runs a command with the secrets of {ProjectManifest.FileName}'s env and --env as environment variables"
        )
    {
        Add(SecretVariables.EnvOption);
        Add(SecretExpiryCheck.FailOnExpiredOption);
        Add(CommandArgument);

        SetAction(serviceProvider.GetCommandAction<RunAction>());
    }

    public class RunAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly ILogger<RunAction> _logger;
        private readonly IManifestProvider _manifestProvider;
        private readonly IOptions<EnvironmentOptions> _options;
        private readonly IOptions<ScopeOptions> _scope;
        private readonly IProcessRunner _processRunner;

        public RunAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IManifestProvider manifestProvider,
            IProcessRunner processRunner,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<RunAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _manifestProvider = manifestProvider;
            _processRunner = processRunner;
            _options = options;
            _scope = scope;
            _logger = logger;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var command = parseResult.GetRequiredValue(CommandArgument);
            var variables = SecretVariables.Collect(_manifestProvider.Get(), parseResult, _scope.Value);
            if (variables.Count == 0)
            {
                _logger.LogWarning(
                    "No secrets to set: add them to the env of {manifest}, or pass {option} NAME=Folder/Secret.",
                    ProjectManifest.FileName,
                    SecretVariables.EnvOption.Name
                );
            }

            var values =
                variables.Count == 0
                    ? []
                    : await SecretVariables.ReadAsync(
                        _apiClient,
                        variables,
                        _options.Value.Name,
                        _logger,
                        parseResult,
                        ct
                    );

            _logger.LogDebug(
                "Running '{command}' with {variables}.",
                command[0],
                string.Join(", ", values.Select(v => v.Name))
            );

            return await _processRunner.RunAsync(
                command,
                values.ToDictionary(v => v.Name, v => v.Value, StringComparer.Ordinal),
                _environment.CurrentDirectory
            );
        }
    }
}
