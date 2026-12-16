using System.Text.RegularExpressions;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Pages.Clients.Models;

/// <summary>
/// The kinds of GitHub Actions runs a credential can be scoped to.
/// </summary>
public enum GitHubRunKind
{
    Branch,
    Tag,
    Environment,
    PullRequest,
}

/// <summary>
/// The values of the federated credential dialog. The presets build the issuer, audience and subject from what users
/// know about their pipeline; <see cref="CustomSubject" /> lets them write the subject themselves.
/// </summary>
public sealed partial class FederatedCredentialForm
{
    public const string GitHubIssuer = "https://token.actions.githubusercontent.com";
    public const string GitLabIssuer = "https://gitlab.com";

    /// <summary>
    /// The audience of Azure Pipelines' tokens from the older issuer, <c>https://vstoken.dev.azure.com/{organization ID}</c>.
    /// </summary>
    public const string AzureDevOpsAudience = "api://AzureADTokenExchange";

    /// <summary>
    /// The audience of Azure Pipelines' tokens from an Entra ID tenant: the application ID of
    /// <c>api://AzureADTokenExchange</c>, as Entra ID writes it in its tokens.
    /// </summary>
    public const string AzureDevOpsEntraAudience = "fb60f99c-7a34-4190-8149-302f77469936";

    public const string AzureDevOpsVstokenIssuerPrefix = "https://vstoken.dev.azure.com/";
    public const string BitbucketIssuerPrefix = "https://api.bitbucket.org/2.0/workspaces/";
    public const string BitbucketIssuerSuffix = "/pipelines-config/identity/oidc";
    public const string BitbucketBranchClaim = "branchName";

    /// <summary>
    /// The branch as TeamCity shows it, e.g. <c>main</c> (<c>branch_name</c> is <c>&lt;default&gt;</c> for the default
    /// branch).
    /// </summary>
    public const string TeamCityBranchClaim = "branch_display_name";

    /// <summary>
    /// The internal ID of TeamCity's root project, the first part of every subject.
    /// </summary>
    public const string TeamCityRootProject = "_Root";

    public string Name { get; set; } = "";

    public FederatedProvider Provider { get; set; } = FederatedProvider.GitHub;

    /// <summary>
    /// Whether the subject is written by hand rather than built from the preset's fields.
    /// </summary>
    public bool CustomSubject { get; set; }

    /// <summary>
    /// The issuer of the generic and Azure DevOps presets.
    /// </summary>
    public string Issuer { get; set; } = "";

    public string Audience { get; set; } = "";

    /// <summary>
    /// The subject when it is written by hand, or of the generic and Azure DevOps presets.
    /// </summary>
    public string Subject { get; set; } = "";

    public List<ClaimCondition> ClaimConditions { get; set; } = [];

    /// <summary>
    /// GitHub: the repository, <c>owner/repo</c>.
    /// </summary>
    public string Repository { get; set; } = "";

    /// <summary>
    /// GitHub: the owner's ID, for the immutable subject format of repositories created after 2026-07-15 (or opted in):
    /// <c>repo:owner@owner-id/repo@repo-id:…</c>. Empty for the older format.
    /// </summary>
    public string OwnerId { get; set; } = "";

    /// <summary>
    /// GitHub: the repository's ID, with <see cref="OwnerId"/>.
    /// </summary>
    public string RepositoryId { get; set; } = "";

    public GitHubRunKind GitHubKind { get; set; } = GitHubRunKind.Branch;

    /// <summary>
    /// GitHub: the branch, tag or environment; GitLab: the branch or tag.
    /// </summary>
    public string Ref { get; set; } = "main";

    /// <summary>
    /// GitLab: the instance URL.
    /// </summary>
    public string GitLabInstance { get; set; } = GitLabIssuer;

    /// <summary>
    /// GitLab: the project path, <c>group/project</c>.
    /// </summary>
    public string ProjectPath { get; set; } = "";

    /// <summary>
    /// GitLab: whether <see cref="Ref" /> is a tag rather than a branch.
    /// </summary>
    public bool IsTag { get; set; }

    /// <summary>
    /// Bitbucket: the workspace's name (its ID in URLs).
    /// </summary>
    public string Workspace { get; set; } = "";

    /// <summary>
    /// Bitbucket: the repository's UUID, with or without braces.
    /// </summary>
    public string RepositoryUuid { get; set; } = "";

    /// <summary>
    /// Bitbucket: the deployment environment's UUID, to trust only the steps that deploy to it; empty for any step.
    /// </summary>
    public string EnvironmentUuid { get; set; } = "";

    /// <summary>
    /// TeamCity: the issuer, <c>https://{server}/app/oidc-jwt</c> or the plugin's issuer URL.
    /// </summary>
    public string TeamCityIssuer { get; set; } = "";

    /// <summary>
    /// TeamCity: whether <see cref="TeamCityId" /> is a project's (all its build configurations, also of subprojects)
    /// rather than a build configuration's.
    /// </summary>
    public bool TeamCityIsProject { get; set; }

    /// <summary>
    /// TeamCity: the internal ID of the build configuration (<c>bt32</c>) or project (<c>project32</c>).
    /// </summary>
    public string TeamCityId { get; set; } = "";

    /// <summary>
    /// The issuer the credential gets.
    /// </summary>
    public string EffectiveIssuer =>
        Provider switch
        {
            FederatedProvider.GitHub => GitHubIssuer,
            FederatedProvider.GitLab => GitLabInstance.Trim().TrimEnd('/'),
            FederatedProvider.Bitbucket => BitbucketIssuerPrefix + Workspace.Trim() + BitbucketIssuerSuffix,
            FederatedProvider.TeamCity => TeamCityIssuer.Trim().TrimEnd('/'),
            _ => Issuer.Trim(),
        };

    /// <summary>
    /// The audience the credential gets.
    /// </summary>
    public string EffectiveAudience =>
        Provider switch
        {
            FederatedProvider.AzureDevOps
                when Issuer.Trim().StartsWith(AzureDevOpsVstokenIssuerPrefix, StringComparison.OrdinalIgnoreCase) =>
                AzureDevOpsAudience,
            FederatedProvider.AzureDevOps => AzureDevOpsEntraAudience,
            _ => Audience.Trim(),
        };

    /// <summary>
    /// The subject the credential gets, empty when there is none.
    /// </summary>
    public string EffectiveSubject =>
        CustomSubject || Provider is FederatedProvider.Generic or FederatedProvider.AzureDevOps
            ? Subject.Trim()
            : Provider switch
            {
                FederatedProvider.GitHub => GitHubKind switch
                {
                    GitHubRunKind.Branch => $"repo:{GitHubRepository}:ref:refs/heads/{Ref.Trim()}",
                    GitHubRunKind.Tag => $"repo:{GitHubRepository}:ref:refs/tags/{Ref.Trim()}",
                    GitHubRunKind.Environment => $"repo:{GitHubRepository}:environment:{Ref.Trim()}",
                    _ => $"repo:{GitHubRepository}:pull_request",
                },
                FederatedProvider.GitLab =>
                    $"project_path:{ProjectPath.Trim()}:ref_type:{(IsTag ? "tag" : "branch")}:ref:{Ref.Trim()}",
                // {repository}[:{environment}]:{step}: any step of the repository (or of the environment)
                FederatedProvider.Bitbucket => EnvironmentUuid.Trim().Length == 0
                    ? $"{Braced(RepositoryUuid)}:*"
                    : $"{Braced(RepositoryUuid)}:{Braced(EnvironmentUuid)}:*",
                // the internal IDs from the root project down: _Root:project31:project32:bt32
                FederatedProvider.TeamCity when !TeamCityIsProject => $"*:{TeamCityId.Trim()}",
                FederatedProvider.TeamCity when TeamCityId.Trim() == TeamCityRootProject => $"{TeamCityRootProject}:*",
                FederatedProvider.TeamCity => $"*:{TeamCityId.Trim()}:*",
                _ => Subject.Trim(),
            };

    /// <summary>
    /// The repository part of a GitHub subject: <c>owner/repo</c>, or <c>owner@owner-id/repo@repo-id</c> with both IDs.
    /// </summary>
    private string GitHubRepository
    {
        get
        {
            var repository = Repository.Trim();
            var slash = repository.IndexOf('/');
            if (slash <= 0 || OwnerId.Trim().Length == 0 || RepositoryId.Trim().Length == 0)
            {
                return repository;
            }

            return $"{repository[..slash]}@{OwnerId.Trim()}/{repository[(slash + 1)..]}@{RepositoryId.Trim()}";
        }
    }

    private static string Braced(string uuid) => $"{{{uuid.Trim().Trim('{', '}')}}}";

    /// <summary>
    /// A new credential's values.
    /// </summary>
    /// <param name="settings">The server's federation settings, for the default audience and GitLab instance.</param>
    public static FederatedCredentialForm New(FederationSettings? settings)
    {
        var form = new FederatedCredentialForm { Audience = settings?.DefaultAudience ?? "" };
        if (
            settings?.Issuers.TryGetValue(nameof(FederatedProvider.GitLab), out var gitLab) == true
            && !string.IsNullOrWhiteSpace(gitLab)
        )
        {
            form.GitLabInstance = gitLab;
        }

        if (settings?.Issuers.TryGetValue(nameof(FederatedProvider.TeamCity), out var teamCity) == true)
        {
            form.TeamCityIssuer = teamCity;
        }

        return form;
    }

    /// <summary>
    /// The values of an existing credential; a subject the preset can't take apart is shown as written.
    /// </summary>
    /// <param name="credential">The credential.</param>
    public static FederatedCredentialForm From(FederatedCredentialInfo credential)
    {
        var form = new FederatedCredentialForm
        {
            Name = credential.Name,
            Provider = credential.Provider,
            Issuer = credential.Issuer,
            Audience = credential.Audience,
            Subject = credential.Subject ?? "",
            ClaimConditions = credential
                .ClaimConditions.Select(c => new ClaimCondition { Name = c.Key, Value = c.Value })
                .ToList(),
        };

        var subject = credential.Subject ?? "";
        switch (credential.Provider)
        {
            case FederatedProvider.GitHub when GitHubSubject().Match(subject) is { Success: true } match:
                form.Repository = match.Groups["repo"].Value;
                if (GitHubImmutableRepository().Match(form.Repository) is { Success: true } ids)
                {
                    form.Repository = $"{ids.Groups["owner"].Value}/{ids.Groups["name"].Value}";
                    form.OwnerId = ids.Groups["ownerId"].Value;
                    form.RepositoryId = ids.Groups["repoId"].Value;
                }

                (form.GitHubKind, form.Ref) = match.Groups switch
                {
                    var g when g["branch"].Success => (GitHubRunKind.Branch, g["branch"].Value),
                    var g when g["tag"].Success => (GitHubRunKind.Tag, g["tag"].Value),
                    var g when g["env"].Success => (GitHubRunKind.Environment, g["env"].Value),
                    _ => (GitHubRunKind.PullRequest, ""),
                };
                break;
            case FederatedProvider.GitLab when GitLabSubject().Match(subject) is { Success: true } match:
                form.GitLabInstance = credential.Issuer;
                form.ProjectPath = match.Groups["path"].Value;
                form.IsTag = match.Groups["type"].Value == "tag";
                form.Ref = match.Groups["ref"].Value;
                break;
            case FederatedProvider.Bitbucket
                when BitbucketSubject().Match(subject) is { Success: true } match
                    && credential.Issuer.StartsWith(BitbucketIssuerPrefix, StringComparison.Ordinal)
                    && credential.Issuer.EndsWith(BitbucketIssuerSuffix, StringComparison.Ordinal):
                form.Workspace = credential.Issuer[BitbucketIssuerPrefix.Length..^BitbucketIssuerSuffix.Length];
                form.RepositoryUuid = match.Groups["repo"].Value;
                form.EnvironmentUuid = match.Groups["env"].Value;
                // the branch has its own field
                form.Ref = form.ClaimConditions.Find(c => c.Name == BitbucketBranchClaim) is { } branch
                    ? branch.Value
                    : "";
                form.ClaimConditions.RemoveAll(c => c.Name == BitbucketBranchClaim);
                break;
            case FederatedProvider.TeamCity when TeamCitySubject().Match(subject) is { Success: true } match:
                form.TeamCityIssuer = credential.Issuer;
                form.TeamCityIsProject = match.Groups["project"].Success || match.Groups["root"].Success;
                form.TeamCityId = match.Groups["root"].Success ? TeamCityRootProject : match.Groups["id"].Value;
                // the branch has its own field
                form.Ref = form.ClaimConditions.Find(c => c.Name == TeamCityBranchClaim) is { } teamCityBranch
                    ? teamCityBranch.Value
                    : "";
                form.ClaimConditions.RemoveAll(c => c.Name == TeamCityBranchClaim);
                break;
            case FederatedProvider.AzureDevOps:
            case FederatedProvider.Generic:
                break;
            default:
                // e.g. a wildcard subject: keep it as written, with the issuer it has
                form.CustomSubject = true;
                form.GitLabInstance = credential.Issuer;
                form.TeamCityIssuer = credential.Issuer;
                if (
                    credential.Issuer.StartsWith(BitbucketIssuerPrefix, StringComparison.Ordinal)
                    && credential.Issuer.EndsWith(BitbucketIssuerSuffix, StringComparison.Ordinal)
                )
                {
                    form.Workspace = credential.Issuer[BitbucketIssuerPrefix.Length..^BitbucketIssuerSuffix.Length];
                }

                break;
        }

        return form;
    }

    /// <summary>
    /// The request that saves the values.
    /// </summary>
    /// <param name="clientId">The client's ID.</param>
    /// <param name="uid">The credential's uid, null for a new one.</param>
    public SaveFederatedCredentialRequest ToRequest(string clientId, Guid? uid)
    {
        var subject = EffectiveSubject;
        var conditions = ClaimConditions
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .GroupBy(c => c.Name.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last().Value.Trim(), StringComparer.Ordinal);
        if (Provider == FederatedProvider.Bitbucket && !CustomSubject && Ref.Trim().Length > 0)
        {
            // Bitbucket's subject has no branch: it's a claim of its own
            conditions[BitbucketBranchClaim] = Ref.Trim();
        }
        else if (Provider == FederatedProvider.TeamCity && !CustomSubject && Ref.Trim().Length > 0)
        {
            // TeamCity's subject has no branch either
            conditions[TeamCityBranchClaim] = Ref.Trim();
        }

        return new SaveFederatedCredentialRequest(
            clientId,
            uid,
            Name.Trim(),
            Provider,
            EffectiveIssuer,
            EffectiveAudience,
            subject.Length == 0 ? null : subject,
            conditions
        );
    }

    [GeneratedRegex(
        @"^repo:(?<repo>[^:*]+):(?:ref:refs/heads/(?<branch>[^*]+)|ref:refs/tags/(?<tag>[^*]+)|environment:(?<env>[^*]+)|pull_request)$"
    )]
    private static partial Regex GitHubSubject();

    [GeneratedRegex(@"^(?<owner>[^/@]+)@(?<ownerId>[^/@]+)/(?<name>[^/@]+)@(?<repoId>[^/@]+)$")]
    private static partial Regex GitHubImmutableRepository();

    [GeneratedRegex(@"^\{(?<repo>[^{}*]+)\}(?::\{(?<env>[^{}*]+)\})?:\*$")]
    private static partial Regex BitbucketSubject();

    [GeneratedRegex(@"^(?:\*:(?<id>[^:*]+)(?<project>:\*)?|(?<root>_Root):\*)$")]
    private static partial Regex TeamCitySubject();

    [GeneratedRegex(@"^project_path:(?<path>[^:*]+):ref_type:(?<type>branch|tag):ref:(?<ref>[^*]+)$")]
    private static partial Regex GitLabSubject();

    /// <summary>
    /// A claim the id token must have.
    /// </summary>
    public sealed class ClaimCondition
    {
        public string Name { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
