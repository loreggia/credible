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
    public const string AzureDevOpsIssuerPrefix = "https://vstoken.dev.azure.com/";
    public const string AzureDevOpsAudience = "api://AzureADTokenExchange";

    public string Name { get; set; } = "";

    public FederatedProvider Provider { get; set; } = FederatedProvider.GitHub;

    /// <summary>
    /// Whether the subject is written by hand rather than built from the preset's fields.
    /// </summary>
    public bool CustomSubject { get; set; }

    /// <summary>
    /// The issuer of the generic preset.
    /// </summary>
    public string Issuer { get; set; } = "";

    public string Audience { get; set; } = "";

    /// <summary>
    /// The subject when it is written by hand or the preset is generic.
    /// </summary>
    public string Subject { get; set; } = "";

    public List<ClaimCondition> ClaimConditions { get; set; } = [];

    /// <summary>
    /// GitHub: the repository, <c>owner/repo</c>.
    /// </summary>
    public string Repository { get; set; } = "";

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
    /// Azure DevOps: the organization's ID (a GUID), the last segment of the issuer.
    /// </summary>
    public string OrganizationId { get; set; } = "";

    public string Organization { get; set; } = "";

    public string Project { get; set; } = "";

    public string ServiceConnection { get; set; } = "";

    /// <summary>
    /// The issuer the credential gets.
    /// </summary>
    public string EffectiveIssuer =>
        Provider switch
        {
            FederatedProvider.GitHub => GitHubIssuer,
            FederatedProvider.GitLab => GitLabInstance.Trim().TrimEnd('/'),
            FederatedProvider.AzureDevOps => AzureDevOpsIssuerPrefix + OrganizationId.Trim(),
            _ => Issuer.Trim(),
        };

    /// <summary>
    /// The audience the credential gets.
    /// </summary>
    public string EffectiveAudience =>
        Provider == FederatedProvider.AzureDevOps ? AzureDevOpsAudience : Audience.Trim();

    /// <summary>
    /// The subject the credential gets, empty when there is none.
    /// </summary>
    public string EffectiveSubject =>
        CustomSubject || Provider == FederatedProvider.Generic
            ? Subject.Trim()
            : Provider switch
            {
                FederatedProvider.GitHub => GitHubKind switch
                {
                    GitHubRunKind.Branch => $"repo:{Repository.Trim()}:ref:refs/heads/{Ref.Trim()}",
                    GitHubRunKind.Tag => $"repo:{Repository.Trim()}:ref:refs/tags/{Ref.Trim()}",
                    GitHubRunKind.Environment => $"repo:{Repository.Trim()}:environment:{Ref.Trim()}",
                    _ => $"repo:{Repository.Trim()}:pull_request",
                },
                FederatedProvider.GitLab =>
                    $"project_path:{ProjectPath.Trim()}:ref_type:{(IsTag ? "tag" : "branch")}:ref:{Ref.Trim()}",
                FederatedProvider.AzureDevOps =>
                    $"sc://{Organization.Trim()}/{Project.Trim()}/{ServiceConnection.Trim()}",
                _ => Subject.Trim(),
            };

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
            case FederatedProvider.AzureDevOps
                when AzureDevOpsSubject().Match(subject) is { Success: true } match
                    && credential.Issuer.StartsWith(AzureDevOpsIssuerPrefix, StringComparison.OrdinalIgnoreCase):
                form.OrganizationId = credential.Issuer[AzureDevOpsIssuerPrefix.Length..];
                form.Organization = match.Groups["org"].Value;
                form.Project = match.Groups["project"].Value;
                form.ServiceConnection = match.Groups["connection"].Value;
                break;
            case FederatedProvider.Generic:
                break;
            default:
                // e.g. a wildcard subject: keep it as written, with the issuer it has
                form.CustomSubject = true;
                form.GitLabInstance = credential.Issuer;
                if (credential.Issuer.StartsWith(AzureDevOpsIssuerPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    form.OrganizationId = credential.Issuer[AzureDevOpsIssuerPrefix.Length..];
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
        return new SaveFederatedCredentialRequest(
            clientId,
            uid,
            Name.Trim(),
            Provider,
            EffectiveIssuer,
            EffectiveAudience,
            subject.Length == 0 ? null : subject,
            ClaimConditions
                .Where(c => !string.IsNullOrWhiteSpace(c.Name))
                .GroupBy(c => c.Name.Trim(), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Last().Value.Trim(), StringComparer.Ordinal)
        );
    }

    [GeneratedRegex(
        @"^repo:(?<repo>[^:*]+):(?:ref:refs/heads/(?<branch>[^*]+)|ref:refs/tags/(?<tag>[^*]+)|environment:(?<env>[^*]+)|pull_request)$"
    )]
    private static partial Regex GitHubSubject();

    [GeneratedRegex(@"^project_path:(?<path>[^:*]+):ref_type:(?<type>branch|tag):ref:(?<ref>[^*]+)$")]
    private static partial Regex GitLabSubject();

    [GeneratedRegex(@"^sc://(?<org>[^/*]+)/(?<project>[^/*]+)/(?<connection>[^*]+)$")]
    private static partial Regex AzureDevOpsSubject();

    /// <summary>
    /// A claim the id token must have.
    /// </summary>
    public sealed class ClaimCondition
    {
        public string Name { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
