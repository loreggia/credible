using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Credible.Server.Authentication;

/// <summary>
/// Clients authenticate with a key pair only (<c>private_key_jwt</c>, RFC 7523): they sign a short-lived client assertion
/// with their private key, and the server knows only the public keys (the application's JSON Web Key Set). Client
/// secrets aren't supported.
/// </summary>
public static class ClientKeyAuthentication
{
    /// <summary>
    /// The token type of the entries that record used client assertions, so they can't be replayed.
    /// </summary>
    public const string UsedAssertionTokenType = "credible_client_assertion";

    /// <summary>
    /// Lets clients authenticate with client assertions only (client secrets are refused), and refuses replayed
    /// assertions.
    /// </summary>
    /// <param name="builder">The OpenIddict server builder.</param>
    public static OpenIddictServerBuilder UseClientKeyAuthentication(this OpenIddictServerBuilder builder)
    {
        builder.AddEventHandler(RejectReplayedClientAssertions.Descriptor);

        // OpenIddict refuses the client authentication methods that aren't listed, e.g. client_secret_post; this runs
        // after the ASP.NET Core integration added client_secret_basic
        builder.Services.PostConfigure<OpenIddictServerOptions>(options =>
        {
            options.ClientAuthenticationMethods.Clear();
            options.ClientAuthenticationMethods.Add(ClientAuthenticationMethods.PrivateKeyJwt);
        });

        return builder;
    }

    /// <summary>
    /// Refuses client assertions without a <c>jti</c> and ones that were already used, by recording each used
    /// assertion as a token entry (hashed <c>client_id</c> and <c>jti</c>; OpenIddict prunes the entries).
    /// </summary>
    public sealed class RejectReplayedClientAssertions : IOpenIddictServerHandler<ProcessAuthenticationContext>
    {
        private readonly IOpenIddictTokenManager _tokenManager;
        private readonly TimeProvider _timeProvider;

        public RejectReplayedClientAssertions(IOpenIddictTokenManager tokenManager, TimeProvider timeProvider)
        {
            _tokenManager = tokenManager;
            _timeProvider = timeProvider;
        }

        public static OpenIddictServerHandlerDescriptor Descriptor { get; } =
            OpenIddictServerHandlerDescriptor
                .CreateBuilder<ProcessAuthenticationContext>()
                .AddFilter<OpenIddictServerHandlerFilters.RequireClientAssertionPrincipal>()
                .UseScopedHandler<RejectReplayedClientAssertions>()
                .SetOrder(OpenIddictServerHandlers.ValidateClientAssertionIssuer.Descriptor.Order + 500)
                .SetType(OpenIddictServerHandlerType.Custom)
                .Build();

        public async ValueTask HandleAsync(ProcessAuthenticationContext context)
        {
            var principal = context.ClientAssertionPrincipal!;
            var jti = principal.GetClaim(Claims.JwtId);
            if (string.IsNullOrEmpty(jti))
            {
                context.Reject(Errors.InvalidClient, "The client assertion has no 'jti' claim.");
                return;
            }

            // the issuer is the client ID, checked by OpenIddict before this handler
            var referenceId = $"client_assertion:{principal.GetClaim(Claims.Issuer)}:{jti}";
            if (await _tokenManager.FindByReferenceIdAsync(referenceId) != null)
            {
                context.Reject(Errors.InvalidClient, "The client assertion was already used.");
                return;
            }

            var now = _timeProvider.GetUtcNow();
            try
            {
                await _tokenManager.CreateAsync(
                    new OpenIddictTokenDescriptor
                    {
                        ReferenceId = referenceId,
                        Type = UsedAssertionTokenType,
                        Status = Statuses.Redeemed,
                        CreationDate = now,
                        RedemptionDate = now,
                        ExpirationDate = principal.GetExpirationDate(),
                    }
                );
            }
            catch (Exception ex) when (ex is OpenIddictExceptions.ValidationException or DbUpdateException)
            {
                // another request with the same assertion won the race (unique reference ID)
                context.Reject(Errors.InvalidClient, "The client assertion was already used.");
            }
        }
    }
}
