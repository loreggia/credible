using Credible.Server.Authentication.Federation;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

/// <summary>
/// What the operations on a client's federated credentials share.
/// </summary>
public static class FederatedCredentials
{
    /// <summary>
    /// The most text the claim conditions of one credential may have, as stored (JSON).
    /// </summary>
    public const int MaxClaimConditionsLength = 4000;

    /// <summary>
    /// Finds a client managed on the clients page and returns the ID of its OpenIddict application.
    /// </summary>
    /// <param name="manager">The application manager.</param>
    /// <param name="clientId">The client ID.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">There's no such client.</exception>
    public static async Task<string> FindApplicationIdAsync(
        IOpenIddictApplicationManager manager,
        string clientId,
        CancellationToken cancellationToken
    )
    {
        var application = await ClientKeys.FindClientAsync(manager, clientId, cancellationToken);
        return await manager.GetIdAsync(application, cancellationToken) ?? throw ApiException.NotFound();
    }

    /// <summary>
    /// Finds a credential of a client.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="applicationId">The ID of the client's application.</param>
    /// <param name="uid">The credential's uid.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">The client has no such credential.</exception>
    public static async Task<FederatedCredentialEntity> FindAsync(
        ApplicationDbContext dbContext,
        string applicationId,
        Guid uid,
        CancellationToken cancellationToken
    )
    {
        return await dbContext.FederatedCredentials.FirstOrDefaultAsync(
            c => c.ApplicationId == applicationId && c.Uid == uid,
            cancellationToken
        ) ?? throw ApiException.NotFound("The federated credential doesn't exist.");
    }

    /// <summary>
    /// Copies a request's values to a credential, trimmed; an empty subject becomes null.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="credential">The credential.</param>
    public static void Apply(SaveFederatedCredentialRequest request, FederatedCredentialEntity credential)
    {
        credential.Name = request.Name.Trim();
        credential.Provider = request.Provider;
        credential.Issuer = request.Issuer.Trim();
        credential.Audience = request.Audience.Trim();
        credential.Subject = string.IsNullOrWhiteSpace(request.Subject) ? null : request.Subject.Trim();
        credential.ClaimConditions = (request.ClaimConditions ?? new Dictionary<string, string>()).ToDictionary(
            p => p.Key.Trim(),
            p => p.Value.Trim(),
            StringComparer.Ordinal
        );
    }

    /// <summary>
    /// Refuses a credential that matches the same tokens as another credential of the client.
    /// </summary>
    /// <param name="dbContext">The database context.</param>
    /// <param name="credential">The credential, with the new values.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="ApiException">The client already has such a credential.</exception>
    public static async Task RequireUniqueAsync(
        ApplicationDbContext dbContext,
        FederatedCredentialEntity credential,
        CancellationToken cancellationToken
    )
    {
        var others = await dbContext
            .FederatedCredentials.AsNoTracking()
            .Where(c =>
                c.ApplicationId == credential.ApplicationId
                && c.Id != credential.Id
                && c.Issuer == credential.Issuer
                && c.Audience == credential.Audience
                && c.Subject == credential.Subject
            )
            .ToListAsync(cancellationToken);

        if (
            others.Any(o =>
                o.ClaimConditions.Count == credential.ClaimConditions.Count
                && !o.ClaimConditions.Except(credential.ClaimConditions).Any()
            )
        )
        {
            throw ApiException.Conflict("The client already has a federated credential with these values.");
        }
    }

    /// <summary>
    /// Converts a credential to its API model.
    /// </summary>
    /// <param name="credential">The credential.</param>
    public static FederatedCredentialInfo ToInfo(FederatedCredentialEntity credential)
    {
        return new FederatedCredentialInfo(
            credential.Uid,
            credential.Name,
            credential.Provider,
            credential.Issuer,
            credential.Audience,
            credential.Subject,
            credential.ClaimConditions,
            credential.LastUsedAt
        );
    }

    /// <summary>
    /// The rules for the values of a credential, shared by adding and changing one.
    /// </summary>
    public sealed class SaveValidator : AbstractValidator<SaveFederatedCredentialRequest>
    {
        public SaveValidator(FederatedIssuerPolicy issuers)
        {
            RuleFor(x => x.ClientId).NotEmpty();
            RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
            RuleFor(x => x.Provider).IsInEnum();
            RuleFor(x => x.Issuer)
                .NotEmpty()
                .MaximumLength(500)
                .Must(issuer => issuers.IsAllowed(issuer?.Trim()))
                .WithMessage(
                    "The issuer isn't one of the server's allowed issuers (Credible:Authentication:FederatedIssuers)."
                );
            RuleFor(x => x.Audience).NotEmpty().MaximumLength(500);
            RuleFor(x => x.Subject).MaximumLength(1000);
            RuleForEach(x => x.ClaimConditions)
                .Must(p => !string.IsNullOrWhiteSpace(p.Key) && !string.IsNullOrWhiteSpace(p.Value))
                .WithMessage("A claim condition needs a claim name and a value.");
            RuleFor(x => x.ClaimConditions)
                .Must(c => c == null || System.Text.Json.JsonSerializer.Serialize(c).Length <= MaxClaimConditionsLength)
                .WithMessage($"The claim conditions may have at most {MaxClaimConditionsLength} characters.");

            RuleFor(x => x)
                .Must(x => !string.IsNullOrWhiteSpace(x.Subject) || x.ClaimConditions is { Count: > 0 })
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage("Set a subject or at least one claim condition.");
            RuleFor(x => x)
                .Must(x =>
                    x.ClaimConditions is { Count: > 0 }
                    || string.IsNullOrWhiteSpace(x.Subject)
                    || x.Subject.Trim().Any(ch => ch != FederationPatterns.Wildcard)
                )
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage(
                    "A subject of only * would trust every pipeline of the issuer: narrow it, or add claim conditions."
                );
        }
    }
}
