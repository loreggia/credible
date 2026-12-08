using Credible.CLI.Configuration;
using Credible.CLI.Login;

namespace Credible.CLI.Commands;

/// <summary>
/// Signs the user out of the server: revokes the stored refresh token on the server and deletes the stored login.
/// </summary>
public sealed class LogoutCommand : Command
{
    public LogoutCommand(IServiceProvider serviceProvider)
        : base(Globals.Commands.Logout, "Signs out: revokes the login on the server and deletes it here")
    {
        SetAction(serviceProvider.GetCommandAction<LogoutAction>());
    }

    public sealed class LogoutAction : CliCommandAction
    {
        private readonly ICredentialStore _credentials;
        private readonly ILogger<LogoutAction> _logger;
        private readonly IOptions<ServerOptions> _serverOptions;
        private readonly UserTokenSource _userLogin;

        public LogoutAction(
            ICredentialStore credentials,
            UserTokenSource userLogin,
            IOptions<ServerOptions> serverOptions,
            ILogger<LogoutAction> logger
        )
            : base(logger)
        {
            _credentials = credentials;
            _userLogin = userLogin;
            _serverOptions = serverOptions;
            _logger = logger;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var server = _serverOptions.Value.Url;

            // removed first: no other command can refresh it then, so its refresh token is the last one
            var login = await _credentials.RemoveAsync(server, ct);
            if (login == null)
            {
                _logger.LogInformation("Not signed in to {server}.", server);
                return Globals.ExitCodes.Success;
            }

            try
            {
                await _userLogin.RevokeAsync(login.RefreshToken, ct);
            }
            catch (CliException ex)
            {
                _logger.LogWarning("The login was deleted here, but not revoked on the server: {error}", ex.Message);
                return ex.ExitCode;
            }

            _logger.LogInformation("Signed out of {server}.", server);
            return Globals.ExitCodes.Success;
        }
    }
}
