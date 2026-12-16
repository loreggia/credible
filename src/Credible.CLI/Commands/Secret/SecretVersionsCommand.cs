using System.Globalization;
using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;

namespace Credible.CLI.Commands.Secret;

/// <summary>
/// Lists the versions of a secret's value for the environment, newest first: one line per version with its number,
/// when and by whom it was set, and whether it's the current value, separated by tabs.
/// </summary>
public sealed class SecretVersionsCommand : Command
{
    public SecretVersionsCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.SecretVersions,
            "Lists the versions of a secret's value, newest first: number, date, author and 'current', tab-separated"
        )
    {
        Add(GetSecretCommand.SecretOption);

        SetAction(serviceProvider.GetCommandAction<SecretVersionsAction>());
    }

    public sealed class SecretVersionsAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly ICliEnvironment _environment;
        private readonly IOptions<EnvironmentOptions> _options;
        private readonly IOptions<ScopeOptions> _scope;

        public SecretVersionsAction(
            IApiClient apiClient,
            ICliEnvironment environment,
            IOptions<EnvironmentOptions> options,
            IOptions<ScopeOptions> scope,
            ILogger<SecretVersionsAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _environment = environment;
            _options = options;
            _scope = scope;
        }

        protected override int NotFoundExitCode => Globals.ExitCodes.SecretNotFound;

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var path = _scope.Value.Resolve(parseResult.GetRequiredValue(GetSecretCommand.SecretOption));
            var environment = _options.Value.Name;

            var secret = await _apiClient.GetSecretValueAsync(path, environment, null, ct);
            var versions = await _apiClient.GetSecretVersionsAsync(secret.Uid, environment, ct);

            await using var stdout = new StreamWriter(_environment.OpenStandardOutput(), new UTF8Encoding(false));
            foreach (var version in versions)
            {
                var created = version.Created.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
                var current = version.IsCurrent ? "\tcurrent" : "";
                await stdout.WriteAsync($"{version.Version}\t{created}\t{version.Creator}{current}\n");
            }

            return Globals.ExitCodes.Success;
        }
    }
}
