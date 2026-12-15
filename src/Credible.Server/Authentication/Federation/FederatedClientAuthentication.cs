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
    /// The claim of the client assertion principal with the uid of the federated credential the client authenticated
    /// with, which tells it apart from a key assertion.
    /// </summary>
    public const string CredentialClaim = "credible_federated_credential";

    /// <summary>
    /// Lets clients authenticate with CI id tokens that match their federated credentials.
    /// </summary>
    /// <param name="builder">The OpenIddict server builder.</param>
    public static OpenIddictServerBuilder UseFederatedClientAuthentication(this OpenIddictServerBuilder builder)
    {
        builder.AddEventHandler(ValidateFederatedClientAssertion.Descriptor);

        builder.Services.AddHttpClient(FederatedIssuerKeys.HttpClientName);
        builder.Services.AddSingleton<FederatedIssuerKeys>();
        builder.Services.AddSingleton<FederatedIssuerPolicy>();
        builder.Services.AddScoped<IFederatedCredentialStore, FederatedCredentialStore>();

        return builder;
    }

    /// <summary>
    /// Whether a client assertion principal stands for a federated id token.
    /// </summary>
    /// <param name="principal">The client assertion principal.</param>
    public static bool IsFederated(ClaimsPrincipal principal) => principal.HasClaim(CredentialClaim);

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
            if (expiresAt - now > maxLifetime)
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

            context.ClientAssertionPrincipal = CreatePrincipal(context, clientId, token, credential, expiresAt);
            context.ValidateClientAssertion = false;

            await _credentials.RecordUseAsync(credential, clientId, token.Subject, now, cancellationToken);
        }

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
            FederatedCredentialEntity credential,
            DateTimeOffset expiresAt
        )
        {
            var identity = new ClaimsIdentity(TokenValidationParameters.DefaultAuthenticationType);
            identity.SetClaim(Claims.Issuer, clientId);
            identity.SetClaim(Claims.Subject, clientId);
            identity.SetClaim(Claims.JwtId, GetTokenId(token));
            identity.SetClaim(CredentialClaim, credential.Uid.ToString());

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
}
