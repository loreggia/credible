using System.Globalization;
using System.Text.RegularExpressions;
using Credible.Server.Authentication.Federation;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Shared.Models.Clients;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

/// <summary>
/// What the operations on a client's federated credentials share.
/// </summary>
public static partial class FederatedCredentials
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
        ) ?? throw ApiException.NotFound(ClientsTexts.FederatedCredentialNotFound);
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
        // compared here, not in the query: matching is case-sensitive, the database's collation may not be
        var others = await dbContext
            .FederatedCredentials.AsNoTracking()
            .Where(c => c.ApplicationId == credential.ApplicationId && c.Id != credential.Id)
            .ToListAsync(cancellationToken);

        if (
            others.Any(o =>
                string.Equals(o.Issuer, credential.Issuer, StringComparison.Ordinal)
                && string.Equals(o.Audience, credential.Audience, StringComparison.Ordinal)
                && string.Equals(o.Subject, credential.Subject, StringComparison.Ordinal)
                && o.ClaimConditions.Count == credential.ClaimConditions.Count
                && !o.ClaimConditions.Except(credential.ClaimConditions).Any()
            )
        )
        {
            throw ApiException.Conflict(ClientsTexts.FederatedCredentialExists);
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
    public sealed partial class SaveValidator : AbstractValidator<SaveFederatedCredentialRequest>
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
                .WithMessage(_ => ClientsTexts.IssuerNotAllowed);
            RuleFor(x => x.Audience).NotEmpty().MaximumLength(500);
            RuleFor(x => x.Subject).MaximumLength(1000);
            RuleForEach(x => x.ClaimConditions)
                .Must(p => !string.IsNullOrWhiteSpace(p.Key) && !string.IsNullOrWhiteSpace(p.Value))
                .WithMessage(_ => ClientsTexts.ClaimConditionIncomplete)
                .Must(p => string.IsNullOrWhiteSpace(p.Value) || !IsOnlyWildcards(p.Value))
                .WithMessage(_ => ClientsTexts.ClaimConditionWildcard)
                .Must(p => p.Key == null || !ReservedClaims.Contains(p.Key.Trim()))
                .WithMessage(_ => ClientsTexts.ClaimConditionReserved);
            RuleFor(x => x.ClaimConditions)
                .Must(c =>
                    c == null || c.Keys.Select(k => k.Trim()).Distinct(StringComparer.Ordinal).Count() == c.Count
                )
                .WithMessage(_ => ClientsTexts.DuplicateClaim);
            RuleFor(x => x.ClaimConditions)
                .Must(c => c == null || System.Text.Json.JsonSerializer.Serialize(c).Length <= MaxClaimConditionsLength)
                .WithMessage(_ =>
                    string.Format(
                        CultureInfo.CurrentCulture,
                        ClientsTexts.ClaimConditionsTooLong,
                        MaxClaimConditionsLength
                    )
                );

            RuleFor(x => x)
                .Must(x => !string.IsNullOrWhiteSpace(x.Subject) || x.ClaimConditions is { Count: > 0 })
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage(_ => ClientsTexts.SubjectOrConditionRequired);
            RuleFor(x => x)
                .Must(x =>
                    x.ClaimConditions is { Count: > 0 }
                    || string.IsNullOrWhiteSpace(x.Subject)
                    || x.Subject.Trim().Any(ch => ch != FederationPatterns.Wildcard)
                )
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage(_ => ClientsTexts.SubjectWildcard);
            RuleFor(x => x)
                .Must(x =>
                    x.Provider != FederatedProvider.AzureDevOps
                    || string.IsNullOrWhiteSpace(x.Subject)
                    || !x.Subject.Contains(FederationPatterns.Wildcard)
                )
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage(_ => ClientsTexts.AzureDevOpsSubject);
            RuleFor(x => x)
                .Must(x =>
                    x.Provider != FederatedProvider.Bitbucket
                    || string.IsNullOrWhiteSpace(x.Subject)
                    || BitbucketSubject().IsMatch(x.Subject.Trim())
                )
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage(_ =>
                    string.Format(
                        CultureInfo.CurrentCulture,
                        ClientsTexts.BitbucketSubject,
                        "{1de489be-ce6a-42a0-a8c8-eadbf1174ac7}:*"
                    )
                );
            RuleFor(x => x)
                .Must(x =>
                    x.Provider != FederatedProvider.TeamCity
                    || string.IsNullOrWhiteSpace(x.Subject)
                    || IsTeamCitySubject(x.Subject.Trim())
                )
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage(_ =>
                    string.Format(CultureInfo.CurrentCulture, ClientsTexts.TeamCitySubject, "*:project32:*", "*:bt32")
                );
            RuleFor(x => x)
                .Must(x => string.IsNullOrWhiteSpace(x.Subject) || HasLiteralOwner(x.Provider, x.Subject.Trim()))
                .WithName(nameof(SaveFederatedCredentialRequest.Subject))
                .WithMessage(x =>
                    x.Provider == FederatedProvider.GitHub
                        ? string.Format(
                            CultureInfo.CurrentCulture,
                            ClientsTexts.GitHubSubject,
                            "repo:acme/web:ref:refs/heads/main"
                        )
                        : string.Format(
                            CultureInfo.CurrentCulture,
                            ClientsTexts.GitLabSubject,
                            "project_path:acme/web:ref_type:branch:ref:main"
                        )
                );
        }

        private static readonly HashSet<string> ReservedClaims = new(StringComparer.Ordinal)
        {
            "iss",
            "aud",
            "sub",
            "exp",
            "nbf",
            "iat",
            "jti",
        };

        // the repository's UUID, then the deployment environment's (optional) and the step's: {repo}[:{env}]:{step}
        [GeneratedRegex(@"^\{[^{}*]+\}(:|$)")]
        private static partial Regex BitbucketSubject();

        private static bool IsOnlyWildcards(string value) => value.Trim().All(ch => ch == FederationPatterns.Wildcard);

        /// <summary>
        /// Whether a TeamCity subject, the internal IDs of the projects down to the build configuration
        /// (<c>_Root:project31:project32:bt32</c>), has whole IDs or <c>*</c> between its colons, so that <c>*</c> stands for
        /// whole IDs: <c>*project32*</c> would also match <c>project320</c> and the personal builds'
        /// <c>user1_project32</c>.
        /// </summary>
        private static bool IsTeamCitySubject(string subject) =>
            subject
                .Split(':')
                .All(part =>
                    part.Length > 0
                    && (part == FederationPatterns.Wildcard.ToString() || !part.Contains(FederationPatterns.Wildcard))
                );

        /// <summary>
        /// Whether a subject of GitHub or GitLab names the owner (GitHub owner, GitLab top-level group) literally, up to
        /// the <c>/</c> after it, so that a wildcard can't reach another owner's pipelines (<c>repo:acme*</c> would
        /// match <c>repo:acme-evil/app</c>). Azure DevOps subjects have no wildcard at all; a generic subject only has
        /// to be more than wildcards.
        /// </summary>
        private static bool HasLiteralOwner(FederatedProvider provider, string subject)
        {
            var prefix = provider switch
            {
                FederatedProvider.GitHub => "repo:",
                FederatedProvider.GitLab => "project_path:",
                _ => null,
            };
            if (prefix == null)
            {
                return true;
            }

            if (!subject.StartsWith(prefix, StringComparison.Ordinal))
            {
                return false;
            }

            var rest = subject[prefix.Length..];
            var slash = rest.IndexOf('/');
            var wildcard = rest.IndexOf(FederationPatterns.Wildcard);
            var colon = rest.IndexOf(':');
            return slash > 0 && (wildcard < 0 || wildcard > slash) && (colon < 0 || colon > slash);
        }
    }
}
