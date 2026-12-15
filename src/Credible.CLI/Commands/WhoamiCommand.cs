using System.Text;
using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Login;
using Credible.Shared.Models.Authentication;

namespace Credible.CLI.Commands;

/// <summary>
/// Shows who the CLI uses the server as: the server, the profile, the environment, the user or client, and when the
/// access token expires.
/// </summary>
public sealed class WhoamiCommand : Command
{
    public WhoamiCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.Whoami,
            "Shows the server, the user or client the CLI authenticates as, and the environment"
        )
    {
        SetAction(serviceProvider.GetCommandAction<WhoamiAction>());
    }

    public sealed class WhoamiAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly IAuthenticationService _authenticationService;
        private readonly ICliEnvironment _environment;
        private readonly IOptions<EnvironmentOptions> _environmentOptions;
        private readonly IProfileProvider _profiles;
        private readonly IOptions<ServerOptions> _serverOptions;
        private readonly TimeProvider _timeProvider;

        public WhoamiAction(
            IApiClient apiClient,
            IAuthenticationService authenticationService,
            IProfileProvider profiles,
            IOptions<ServerOptions> serverOptions,
            IOptions<EnvironmentOptions> environmentOptions,
            ICliEnvironment environment,
            TimeProvider timeProvider,
            ILogger<WhoamiAction> logger
        )
            : base(logger)
        {
            _apiClient = apiClient;
            _authenticationService = authenticationService;
            _profiles = profiles;
            _serverOptions = serverOptions;
            _environmentOptions = environmentOptions;
            _environment = environment;
            _timeProvider = timeProvider;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var method = _authenticationService.GetMethod();
            var token = await _authenticationService.GetAccessTokenAsync(ct);
            var identity = await _apiClient.GetIdentityAsync(ct);

            var name = identity.Type switch
            {
                IdentityType.User when !string.IsNullOrEmpty(identity.Email) => $"{identity.Name} <{identity.Email}>",
                IdentityType.Client => $"{identity.Name} ({identity.Id})",
                _ => identity.Name,
            };
            var expiresIn = token.ExpiresAt - _timeProvider.GetUtcNow();

            await using var stdout = new StreamWriter(_environment.OpenStandardOutput(), new UTF8Encoding(false));
            await stdout.WriteLineAsync($"Server:      {_serverOptions.Value.Url}");
            await stdout.WriteLineAsync($"Profile:     {_profiles.Name}");
            await stdout.WriteLineAsync(
                $"Environment: {_environmentOptions.Value.Name ?? "(none: the default values)"}"
            );
            await stdout.WriteLineAsync(
                $"As:          {name} ({(identity.Type == IdentityType.Client ? "client" : "user")})"
            );
            await stdout.WriteLineAsync(
                $"Method:      {method switch
                {
                    AuthenticationMethod.UserLogin => $"credible {Globals.Commands.Login}",
                    AuthenticationMethod.Federated => "federated (CI id token)",
                    _ => "client credentials",
                }}"
            );
            await stdout.WriteLineAsync(
                $"Token:       expires {token.ExpiresAt.ToLocalTime():yyyy-MM-dd HH:mm:ss zzz} (in {Math.Max(0, (int)expiresIn.TotalMinutes)} min)"
            );
            return Globals.ExitCodes.Success;
        }
    }
}
