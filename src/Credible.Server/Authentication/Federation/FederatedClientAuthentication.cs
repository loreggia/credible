using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Credible.Server.DataAccess.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Credible.Server.Authentication.Federation;

/// <summary>
/// Workload identity federation: a CI job authenticates as a client with its OIDC id token as the client assertion
/// (RFC 7523) instead of one signed with the client's key, when the token's issuer is allowed and the token matches one of
/// the client's federated credentials. Unlike key assertions, an id token may be used until it expires: GitLab gives a
/// job one token for all its steps.
/// </summary>
public static class FederatedClientAuthentication
{
    /// <summary>
    /// The transaction property with the <see cref="FederatedUse"/> of a request whose client authenticated with a
    /// federated id token. A transaction property, not a claim: a key assertion's claims are the client's to choose.
    /// </summary>
    private const string UseProperty = "credible:federated_use";

    /// <summary>
    /// Lets clients authenticate with CI id tokens that match their federated credentials.
    /// </summary>
    /// <param name="builder">The OpenIddict server builder.</param>
    public static OpenIddictServerBuilder UseFederatedClientAuthentication(this OpenIddictServerBuilder builder)
    {
        builder.AddEventHandler(ValidateFederatedClientAssertion.Descriptor);
        builder.AddEventHandler(RecordFederatedUse.Descriptor);

        builder.Services.AddHttpClient(FederatedIssuerKeys.HttpClientName, client =>
            client.Timeout = FederatedIssuerKeys.FetchTimeout
        );
        builder.Services.AddSingleton<FederatedIssuerKeys>();
        builder.Services.AddSingleton<FederatedIssuerPolicy>();
        builder.Services.AddScoped<IFederatedCredentialStore, FederatedCredentialStore>();

        return builder;
    }

    /// <summary>
    /// Whether the client of a request authenticated with a federated id token (set by
    /// <see cref="ValidateFederatedClientAssertion"/> only).
    /// </summary>
    /// <param name="transaction">The request's transaction.</param>
    public static bool IsFederated(OpenIddictServerTransaction transaction) =>
        transaction.Properties.TryGetValue(UseProperty, out var use) && use is FederatedUse;

    /// <summary>
    /// Validates a client assertion issued by someone other than the client (a CI id token) against the client's
    /// federated credentials, before OpenIddict would validate it as a key assertion. A matching token is replaced by a
    /// principal like a key assertion's (issuer and subject the client ID, audience this server), so OpenIddict's own
    /// checks of the client still run; OpenIddict's key validation is skipped for it.
    /// </summary>
    public sealed class ValidateFederatedClientAssertion : IOpenIddictServerHandler<ProcessAuthenticationContext>
    {
        private static readonly JsonWebTokenHandler TokenHandler = new();

        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly IFederatedCredentialStore _credentials;
        private readonly FederatedIssuerPolicy _issuers;
        private readonly FederatedIssuerKeys _keys;
        private readonly ILogger<ValidateFederatedClientAssertion> _logger;
        private readonly IOptionsMonitor<AuthenticationOptions> _options;
        private readonly TimeProvider _timeProvider;

        public ValidateFederatedClientAssertion(
            IOpenIddictApplicationManager applicationManager,
            IFederatedCredentialStore credentials,
            FederatedIssuerPolicy issuers,
            FederatedIssuerKeys keys,
            IOptionsMonitor<AuthenticationOptions> options,
            ILogger<ValidateFederatedClientAssertion> logger,
            TimeProvider timeProvider
        )
        {
            _applicationManager = applicationManager;
            _credentials = credentials;
            _issuers = issuers;
            _keys = keys;
            _options = options;
            _logger = logger;
            _timeProvider = timeProvider;
        }

        public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
            OpenIddictServerHandlerDescriptor
                .CreateBuilder<ProcessAuthenticationContext>()
                .AddFilter<OpenIddictServerHandlerFilters.RequireClientAssertionValidated>()
                .UseScopedHandler<ValidateFederatedClientAssertion>()
                .SetOrder(OpenIddictServerHandlers.ValidateClientAssertion.Descriptor.Order - 500)
                .SetType(OpenIddictServerHandlerType.Custom)
                .Build();

        public async ValueTask HandleAsync(ProcessAuthenticationContext context)
        {
            var clientId = context.ClientId ?? context.Request?.ClientId;
            if (
                context.EndpointType != OpenIddictServerEndpointType.Token
                || context.Request?.IsClientCredentialsGrantType() != true
                || context.ClientAssertionType != ClientAssertionTypes.JwtBearer
                || string.IsNullOrEmpty(context.ClientAssertion)
                || string.IsNullOrEmpty(clientId)
                || !TokenHandler.CanReadToken(context.ClientAssertion)
            )
            {
                return;
            }

            var token = new JsonWebToken(context.ClientAssertion);
            var issuer = token.Issuer;

            // a key assertion is issued by the client itself; OpenIddict validates it
            if (string.IsNullOrEmpty(issuer) || string.Equals(issuer, clientId, StringComparison.Ordinal))
            {
                return;
            }

            var cancellationToken = context.CancellationToken;

            if (!_issuers.IsAllowed(issuer))
            {
                _logger.LogInformation(
                    "Client {clientId} sent an id token of {issuer}, which isn't an allowed federated issuer.",
                    clientId,
                    issuer
                );
                context.Reject(Errors.InvalidClient, "The client assertion's issuer isn't trusted.");
                return;
            }

            var application = await _applicationManager.FindByClientIdAsync(clientId, cancellationToken);
            var applicationId =
                application == null ? null : await _applicationManager.GetIdAsync(application, cancellationToken);
            var credentials =
                applicationId == null ? [] : await _credentials.FindAsync(applicationId, issuer, cancellationToken);
            if (credentials.Count == 0)
            {
                _logger.LogInformation("Client {clientId} has no federated credential for {issuer}.", clientId, issuer);
                context.Reject(Errors.InvalidClient, "The client doesn't trust the client assertion's issuer.");
                return;
            }

            TokenValidationResult result;
            try
            {
                var audiences = credentials.Select(c => c.Audience).Distinct(StringComparer.Ordinal).ToList();
                result = await ValidateAsync(token, issuer, audiences, refreshKeys: false, cancellationToken);
                if (result.Exception is SecurityTokenSignatureKeyNotFoundException)
                {
                    // the issuer may have rotated its keys since they were fetched
                    result = await ValidateAsync(token, issuer, audiences, refreshKeys: true, cancellationToken);
                }
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "The keys of the federated issuer {issuer} couldn't be fetched.", issuer);
                context.Reject(Errors.InvalidClient, "The client assertion's issuer couldn't be reached.");
                return;
            }

            if (!result.IsValid)
            {
                _logger.LogInformation(
                    "The id token of {issuer} sent by client {clientId} isn't valid: {error}",
                    issuer,
                    clientId,
                    result.Exception?.Message
                );
                context.Reject(Errors.InvalidClient, "The client assertion isn't valid.");
                return;
            }

            var now = _timeProvider.GetUtcNow();
            var maxLifetime = _options.CurrentValue.FederatedTokenMaxLifetime;
            DateTimeOffset expiresAt = DateTime.SpecifyKind(token.ValidTo, DateTimeKind.Utc);
            if (expiresAt - now > maxLifetime + LifetimeTolerance)
            {
                context.Reject(
                    Errors.InvalidClient,
                    $"The client assertion must expire within {maxLifetime.TotalHours:0.##} hours."
                );
                return;
            }

            var credential = credentials.FirstOrDefault(c => FederatedCredentialMatcher.Matches(c, token));
            if (credential == null)
            {
                _logger.LogInformation(
                    "The id token of {issuer} for subject {subject} matches none of client {clientId}'s federated credentials.",
                    issuer,
                    token.Subject,
                    clientId
                );
                context.Reject(Errors.InvalidClient, "The client assertion matches none of the client's credentials.");
                return;
            }

            context.ClientAssertionPrincipal = CreatePrincipal(context, clientId, token, expiresAt);
            context.ValidateClientAssertion = false;
            context.Transaction.Properties[UseProperty] = new FederatedUse(credential, clientId, token.Subject);
        }

        /// <summary>
        /// How far a token may outlast <see cref="AuthenticationOptions.FederatedTokenMaxLifetime"/>: Entra ID adds 5
        /// minutes to its tokens' lifetime (Azure Pipelines' tokens are valid for 24 hours and 5 minutes), and the clocks
        /// may differ.
        /// </summary>
        internal static readonly TimeSpan LifetimeTolerance = TimeSpan.FromMinutes(10);

        private async Task<TokenValidationResult> ValidateAsync(
            JsonWebToken token,
            string issuer,
            IReadOnlyList<string> audiences,
            bool refreshKeys,
            CancellationToken cancellationToken
        )
        {
            var keys = await _keys.GetSigningKeysAsync(issuer, refreshKeys, cancellationToken);
            return await TokenHandler.ValidateTokenAsync(
                token,
                new TokenValidationParameters
                {
                    ValidIssuer = issuer,
                    ValidAudiences = audiences,
                    IssuerSigningKeys = keys,
                    // only the key with the token's kid, so an unknown kid is reported as such
                    TryAllIssuerSigningKeys = false,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                }
            );
        }

        private static ClaimsPrincipal CreatePrincipal(
            ProcessAuthenticationContext context,
            string clientId,
            JsonWebToken token,
            DateTimeOffset expiresAt
        )
        {
            var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType);
            identity.SetClaim(Claims.Issuer, clientId);
            identity.SetClaim(Claims.Subject, clientId);
            identity.SetClaim(Claims.JwtId, GetTokenId(token));

            var principal = new ClaimsPrincipal(identity);
            principal.SetAudiences(context.Options.Issuer?.AbsoluteUri ?? context.BaseUri?.AbsoluteUri ?? clientId);
            principal.SetExpirationDate(expiresAt);

            return principal;
        }

        private static string GetTokenId(JsonWebToken token)
        {
            if (!string.IsNullOrEmpty(token.Id))
            {
                return $"{token.Issuer}:{token.Id}";
            }

            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token.EncodedToken)));
        }
    }

    /// <summary>
    /// Records the use of a federated credential (its last use and an audit entry) once the token request has
    /// succeeded, i.e. when the token is issued, so a request that a later check refuses isn't recorded as a login.
    /// </summary>
    public sealed class RecordFederatedUse : IOpenIddictServerHandler<ProcessSignInContext>
    {
        private readonly IFederatedCredentialStore _credentials;
        private readonly TimeProvider _timeProvider;

        public RecordFederatedUse(IFederatedCredentialStore credentials, TimeProvider timeProvider)
        {
            _credentials = credentials;
            _timeProvider = timeProvider;
        }

        public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
            OpenIddictServerHandlerDescriptor
                .CreateBuilder<ProcessSignInContext>()
                .UseScopedHandler<RecordFederatedUse>()
                // once the tokens are generated and attached to the response (handlers ordered after the last of
                // OpenIddict's sign-in handlers aren't reached)
                .SetOrder(OpenIddictServerHandlers.AttachSignInParameters.Descriptor.Order + 500)
                .SetType(OpenIddictServerHandlerType.Custom)
                .Build();

        public async ValueTask HandleAsync(ProcessSignInContext context)
        {
            if (
                context.EndpointType == OpenIddictServerEndpointType.Token
                && context.Transaction.Properties.TryGetValue(UseProperty, out var value)
                && value is FederatedUse use
            )
            {
                await _credentials.RecordUseAsync(
                    use.Credential,
                    use.ClientId,
                    use.Subject,
                    _timeProvider.GetUtcNow(),
                    context.CancellationToken
                );
            }
        }
    }

    /// <summary>
    /// The federated credential a request's client authenticated with.
    /// </summary>
    /// <param name="Credential">The credential.</param>
    /// <param name="ClientId">The client's ID.</param>
    /// <param name="Subject">The id token's subject.</param>
    private sealed record FederatedUse(FederatedCredentialEntity Credential, string ClientId, string? Subject);
}
