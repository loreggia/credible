using Credible.CLI.Api;
using Credible.CLI.Configuration;
using Credible.CLI.Login;
using Credible.Shared.Models.Authentication;
using Duende.IdentityModel;
using Duende.IdentityModel.Client;

namespace Credible.CLI.Commands;

/// <summary>
/// Signs the user in, so the CLI uses the API as them: in the browser (authorization code with PKCE, redirected to the
/// CLI's loopback listener) or with the device flow (<c>--device</c>, or without a browser). The refresh token is
/// stored for the server (<see cref="UserTokenSource.StoreAsync"/>) and the server becomes the profile's.
/// </summary>
public sealed class LoginCommand : Command
{
    public static readonly Option<bool> DeviceOption = new("--device")
    {
        Description =
            "Sign in on another device: shows a URL and a code to enter there, instead of opening the browser",
    };

    public static readonly Option<bool> NoBrowserOption = new("--no-browser")
    {
        Description = "Don't open the browser: shows the sign-in URL to open in a browser on this computer",
    };

    /// <summary>
    /// How long the browser sign-in may take.
    /// </summary>
    public static readonly TimeSpan BrowserTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The scopes of the login: the API, and a refresh token to keep it.
    /// </summary>
    public const string Scope = $"{SharedGlobals.Scopes.Api} {OidcConstants.StandardScopes.OfflineAccess}";

    public LoginCommand(IServiceProvider serviceProvider)
        : base(
            Globals.Commands.Login,
            "Signs in as yourself, in the browser or with --device, and keeps the login for the server"
        )
    {
        Add(DeviceOption);
        Add(NoBrowserOption);
        SetAction(serviceProvider.GetCommandAction<LoginAction>());
    }

    public sealed class LoginAction : CliCommandAction
    {
        private readonly IApiClient _apiClient;
        private readonly IAuthenticationApiClient _authenticationApiClient;
        private readonly IAuthenticationService _authenticationService;
        private readonly IBrowser _browser;
        private readonly ILogger<LoginAction> _logger;
        private readonly IProfileProvider _profiles;
        private readonly IOptions<ServerOptions> _serverOptions;
        private readonly TimeProvider _timeProvider;
        private readonly UserTokenSource _userLogin;

        public LoginAction(
            IAuthenticationApiClient authenticationApiClient,
            IApiClient apiClient,
            IAuthenticationService authenticationService,
            UserTokenSource userLogin,
            IProfileProvider profiles,
            IBrowser browser,
            IOptions<ServerOptions> serverOptions,
            TimeProvider timeProvider,
            ILogger<LoginAction> logger
        )
            : base(logger)
        {
            _authenticationApiClient = authenticationApiClient;
            _apiClient = apiClient;
            _authenticationService = authenticationService;
            _userLogin = userLogin;
            _profiles = profiles;
            _browser = browser;
            _serverOptions = serverOptions;
            _timeProvider = timeProvider;
            _logger = logger;
        }

        protected override async Task<int> ExecuteAsync(ParseResult parseResult, CancellationToken ct)
        {
            var server = _serverOptions.Value.Url;
            var discovery = await Discovery.GetAsync(_authenticationApiClient, ct);

            var noBrowser = parseResult.GetValue(NoBrowserOption);
            var useDevice = parseResult.GetValue(DeviceOption);
            if (!useDevice && !noBrowser && !_browser.IsAvailable)
            {
                _logger.LogInformation("No browser to open here, so signing in with a code on another device.");
                useDevice = true;
            }

            var requestedAt = _timeProvider.GetUtcNow();
            var tokenResponse = useDevice
                ? await DeviceFlowAsync(discovery, ct)
                : await BrowserFlowAsync(discovery, noBrowser, ct);

            await _userLogin.StoreAsync(tokenResponse, requestedAt, ct);
            await SaveProfileAsync(parseResult, server, ct);

            // a client's credentials win over the login, see AuthenticationService
            var method = _authenticationService.GetMethod();
            if (method == AuthenticationMethod.ClientCredentials)
            {
                _logger.LogWarning(
                    "Signed in to {server}, but client credentials are set ({clientId}/{clientKey} or "
                        + "Credible__Authentication__ClientId/ClientKey), so commands use the client instead.",
                    server,
                    Globals.GlobalOptions.ClientId,
                    Globals.GlobalOptions.ClientKey
                );
                return Globals.ExitCodes.Success;
            }

            if (method == AuthenticationMethod.Federated)
            {
                _logger.LogWarning(
                    "Signed in to {server}, but federated authentication is set ({federated} or "
                        + "Credible__Authentication__Federated), so commands use the client instead.",
                    server,
                    Globals.GlobalOptions.Federated
                );
                return Globals.ExitCodes.Success;
            }

            var identity = await _apiClient.GetIdentityAsync(ct);
            _logger.LogInformation(
                "Signed in to {server} as {name}{email}.",
                server,
                identity.Name,
                identity.Type == IdentityType.User && !string.IsNullOrEmpty(identity.Email)
                    ? $" <{identity.Email}>"
                    : ""
            );
            return Globals.ExitCodes.Success;
        }

        private async Task<TokenResponse> BrowserFlowAsync(
            DiscoveryDocumentResponse discovery,
            bool noBrowser,
            CancellationToken ct
        )
        {
            using var listener = new LoopbackListener();
            var pkce = Pkce.Create();
            var state = Pkce.RandomValue();
            var url = new RequestUrl(discovery.AuthorizeEndpoint!).CreateAuthorizeUrl(
                clientId: SharedGlobals.CliClientId,
                responseType: OidcConstants.ResponseTypes.Code,
                scope: Scope,
                redirectUri: listener.RedirectUri,
                state: state,
                codeChallenge: pkce.Challenge,
                codeChallengeMethod: Pkce.Method
            );

            if (noBrowser)
            {
                _logger.LogInformation(
                    "To sign in, open in a browser on this computer:{newLine}{url}",
                    Environment.NewLine,
                    url
                );
            }
            else
            {
                _logger.LogInformation(
                    "Opening the browser to sign in. If it doesn't open, go to:{newLine}{url}",
                    Environment.NewLine,
                    url
                );
                if (!_browser.TryOpen(url))
                {
                    _logger.LogWarning(
                        "Could not open the browser. Open the URL above in a browser on this computer, or run "
                            + "`credible {login} {device}`.",
                        Globals.Commands.Login,
                        DeviceOption.Name
                    );
                }
            }

            string code;
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(BrowserTimeout);
                try
                {
                    code = await listener.WaitForCodeAsync(state, timeout.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    throw new CliException(
                        Globals.ExitCodes.AuthenticationFailed,
                        logMessage: true,
                        $"The sign-in didn't finish within {BrowserTimeout.TotalMinutes} minutes; run the command again, "
                            + $"or sign in with {DeviceOption.Name}."
                    );
                }
            }

            var tokenResponse = await _authenticationApiClient.RequestAuthorizationCodeTokenAsync(
                new AuthorizationCodeTokenRequest
                {
                    Address = discovery.TokenEndpoint,
                    ClientId = SharedGlobals.CliClientId,
                    ClientCredentialStyle = ClientCredentialStyle.PostBody,
                    Code = code,
                    RedirectUri = listener.RedirectUri,
                    CodeVerifier = pkce.Verifier,
                },
                ct
            );
            // checked when it's stored
            return tokenResponse;
        }

        private async Task<TokenResponse> DeviceFlowAsync(DiscoveryDocumentResponse discovery, CancellationToken ct)
        {
            var authorization = await _authenticationApiClient.RequestDeviceAuthorizationAsync(
                new DeviceAuthorizationRequest
                {
                    Address = discovery.DeviceAuthorizationEndpoint,
                    ClientId = SharedGlobals.CliClientId,
                    ClientCredentialStyle = ClientCredentialStyle.PostBody,
                    Scope = Scope,
                },
                ct
            );
            if (authorization.ErrorType == ResponseErrorType.Exception)
            {
                throw new CliException(
                    Globals.ExitCodes.ConnectionFailed,
                    logMessage: true,
                    $"Could not connect to the device authorization endpoint: {authorization.Error}"
                );
            }

            if (authorization.IsError || string.IsNullOrEmpty(authorization.DeviceCode))
            {
                throw new CliException(
                    Globals.ExitCodes.AuthenticationFailed,
                    logMessage: true,
                    $"The server refused the sign-in: {authorization.ErrorDescription ?? authorization.Error}"
                );
            }

            _logger.LogInformation(
                "To sign in, open {uri} in a browser and enter the code {code}.",
                authorization.VerificationUri,
                authorization.UserCode
            );
            if (!string.IsNullOrEmpty(authorization.VerificationUriComplete))
            {
                _logger.LogInformation("Or open {uri}, which has the code.", authorization.VerificationUriComplete);
            }

            var interval = TimeSpan.FromSeconds(authorization.Interval > 0 ? authorization.Interval : 5);
            var expiresAt = _timeProvider.GetUtcNow() + TimeSpan.FromSeconds(authorization.ExpiresIn ?? 600);
            while (true)
            {
                await Task.Delay(interval, _timeProvider, ct);

                var tokenResponse = await _authenticationApiClient.RequestDeviceTokenAsync(
                    new DeviceTokenRequest
                    {
                        Address = discovery.TokenEndpoint,
                        ClientId = SharedGlobals.CliClientId,
                        ClientCredentialStyle = ClientCredentialStyle.PostBody,
                        DeviceCode = authorization.DeviceCode,
                    },
                    ct
                );

                if (!tokenResponse.IsError)
                {
                    return tokenResponse;
                }

                switch (tokenResponse.Error)
                {
                    case OidcConstants.TokenErrors.AuthorizationPending:
                        break;
                    // e.g. a dropped connection: the code is still valid, so the next poll may get through
                    case var _ when tokenResponse.ErrorType == ResponseErrorType.Exception:
                        _logger.LogDebug("Polling for the sign-in failed: {error}", tokenResponse.Error);
                        break;
                    case OidcConstants.TokenErrors.SlowDown:
                        interval += TimeSpan.FromSeconds(5);
                        break;
                    case OidcConstants.TokenErrors.AccessDenied:
                        throw new CliException(
                            Globals.ExitCodes.AuthenticationFailed,
                            logMessage: true,
                            "The sign-in was denied."
                        );
                    case OidcConstants.TokenErrors.ExpiredToken:
                        throw Expired();
                    default:
                        // fails when it's stored
                        return tokenResponse;
                }

                if (_timeProvider.GetUtcNow() >= expiresAt)
                {
                    throw Expired();
                }
            }

            static CliException Expired() =>
                new(
                    Globals.ExitCodes.AuthenticationFailed,
                    logMessage: true,
                    "The code has expired; run the command again."
                );
        }

        /// <summary>
        /// Makes the server the profile's, if the profile has none or it was passed with <c>--server</c> (the profile's
        /// environment was one of the previous server, so it's removed), and stores <c>--environment</c> as the
        /// profile's environment if the server is the profile's.
        /// </summary>
        private async Task SaveProfileAsync(ParseResult parseResult, string server, CancellationToken ct)
        {
            var profile = _profiles.Get();
            var changed = false;

            var serverPassed = !string.IsNullOrEmpty(parseResult.GetValue<string?>(Globals.GlobalOptions.Server));
            if (
                string.IsNullOrEmpty(profile.Server)
                || (serverPassed && !CredentialStore.IsSameServer(profile.Server, server))
            )
            {
                profile.Server = server;
                profile.Environment = null;
                changed = true;
            }

            var environment = parseResult.GetValue<string?>(Globals.GlobalOptions.Environment);
            var isProfilesServer = CredentialStore.IsSameServer(profile.Server, server);
            if (!string.IsNullOrEmpty(environment) && environment != profile.Environment)
            {
                if (isProfilesServer)
                {
                    profile.Environment = environment;
                    changed = true;
                }
                else
                {
                    // e.g. the server of a project's credible.json: the profile is for another one
                    _logger.LogInformation(
                        "The environment isn't stored in profile '{profile}': it's for {profileServer}, not {server}.",
                        _profiles.Name,
                        profile.Server,
                        server
                    );
                }
            }

            if (changed)
            {
                await _profiles.SaveAsync(profile, ct);
                _logger.LogInformation(
                    "Profile '{profile}': server {server}{environment}.",
                    _profiles.Name,
                    profile.Server,
                    profile.Environment != null ? $", environment {profile.Environment}" : ""
                );
            }
        }
    }
}
