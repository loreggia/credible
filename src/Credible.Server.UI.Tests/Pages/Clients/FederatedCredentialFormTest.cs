using Credible.Server.UI.Pages.Clients.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Tests.Pages.Clients;

public class FederatedCredentialFormTest
{
    private static readonly FederationSettings Settings = new(
        new Dictionary<string, string> { ["GitLab"] = "https://gitlab.example.com" },
        "https://credible.example.com/"
    );

    [Test]
    [Arguments(GitHubRunKind.Branch, "main", "repo:acme/web:ref:refs/heads/main")]
    [Arguments(GitHubRunKind.Tag, "v1.0.0", "repo:acme/web:ref:refs/tags/v1.0.0")]
    [Arguments(GitHubRunKind.Environment, "production", "repo:acme/web:environment:production")]
    [Arguments(GitHubRunKind.PullRequest, "", "repo:acme/web:pull_request")]
    public async Task GitHub_BuildsTheSubject(GitHubRunKind kind, string reference, string subject)
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Repository = " acme/web ";
        form.GitHubKind = kind;
        form.Ref = reference;

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Issuer).IsEqualTo(FederatedCredentialForm.GitHubIssuer);
        await Assert.That(request.Audience).IsEqualTo("https://credible.example.com/");
        await Assert.That(request.Subject).IsEqualTo(subject);
        await Assert.That(FederatedCredentialForm.From(Info(request)).EffectiveSubject).IsEqualTo(subject);
    }

    [Test]
    [Arguments(GitHubRunKind.Branch, "main", "repo:acme@123456/web@456789:ref:refs/heads/main")]
    [Arguments(GitHubRunKind.Tag, "v1.0.0", "repo:acme@123456/web@456789:ref:refs/tags/v1.0.0")]
    [Arguments(GitHubRunKind.Environment, "production", "repo:acme@123456/web@456789:environment:production")]
    [Arguments(GitHubRunKind.PullRequest, "", "repo:acme@123456/web@456789:pull_request")]
    public async Task GitHub_WithIds_BuildsTheImmutableSubject(GitHubRunKind kind, string reference, string subject)
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Repository = "acme/web";
        form.OwnerId = " 123456 ";
        form.RepositoryId = "456789";
        form.GitHubKind = kind;
        form.Ref = reference;

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Subject).IsEqualTo(subject);

        var edited = FederatedCredentialForm.From(Info(request));
        await Assert.That(edited.CustomSubject).IsFalse();
        await Assert.That(edited.Repository).IsEqualTo("acme/web");
        await Assert.That(edited.OwnerId).IsEqualTo("123456");
        await Assert.That(edited.RepositoryId).IsEqualTo("456789");
        await Assert.That(edited.GitHubKind).IsEqualTo(kind);
        await Assert.That(edited.EffectiveSubject).IsEqualTo(subject);
    }

    [Test]
    public async Task GitHub_WithOnlyOneId_UsesTheOlderFormat()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Repository = "acme/web";
        form.OwnerId = "123456";

        await Assert.That(form.ToRequest("client-1", null).Subject).IsEqualTo("repo:acme/web:ref:refs/heads/main");
    }

    [Test]
    [Arguments("1de489be-ce6a-42a0-a8c8-eadbf1174ac7", "", "main", "{1de489be-ce6a-42a0-a8c8-eadbf1174ac7}:*", true)]
    [Arguments(
        "{1de489be-ce6a-42a0-a8c8-eadbf1174ac7}",
        "{bd715740-c970-486b-b68a-b421ec2a1f8b}",
        "",
        "{1de489be-ce6a-42a0-a8c8-eadbf1174ac7}:{bd715740-c970-486b-b68a-b421ec2a1f8b}:*",
        false
    )]
    public async Task Bitbucket_BuildsTheIssuerSubjectAndBranchCondition(
        string repository,
        string environment,
        string branch,
        string subject,
        bool hasBranch
    )
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Provider = FederatedProvider.Bitbucket;
        form.Workspace = "acme";
        form.RepositoryUuid = repository;
        form.EnvironmentUuid = environment;
        form.Ref = branch;
        form.ClaimConditions = [new() { Name = "pipelineUuid", Value = "{p}" }];

        var request = form.ToRequest("client-1", null);

        await Assert
            .That(request.Issuer)
            .IsEqualTo("https://api.bitbucket.org/2.0/workspaces/acme/pipelines-config/identity/oidc");
        await Assert.That(request.Audience).IsEqualTo("https://credible.example.com/");
        await Assert.That(request.Subject).IsEqualTo(subject);
        await Assert.That(request.ClaimConditions!.ContainsKey("branchName")).IsEqualTo(hasBranch);
        await Assert.That(request.ClaimConditions!["pipelineUuid"]).IsEqualTo("{p}");

        var edited = FederatedCredentialForm.From(Info(request));
        await Assert.That(edited.CustomSubject).IsFalse();
        await Assert.That(edited.Workspace).IsEqualTo("acme");
        await Assert.That(edited.Ref).IsEqualTo(branch);
        await Assert.That(edited.ClaimConditions.Select(c => c.Name)).IsEquivalentTo(["pipelineUuid"]);
        await Assert.That(edited.ToRequest("client-1", null)).IsEquivalentTo(request);
    }

    [Test]
    [Arguments(false, " bt32 ", "main", "*:bt32", true)]
    [Arguments(true, "project32", "", "*:project32:*", false)]
    [Arguments(true, "_Root", "", "_Root:*", false)]
    public async Task TeamCity_BuildsTheSubjectAndBranchCondition(
        bool isProject,
        string id,
        string branch,
        string subject,
        bool hasBranch
    )
    {
        var form = FederatedCredentialForm.New(
            Settings with
            {
                Issuers = new Dictionary<string, string> { ["TeamCity"] = "https://teamcity.example.com/app/oidc-jwt" },
            }
        );
        form.Provider = FederatedProvider.TeamCity;
        form.TeamCityIsProject = isProject;
        form.TeamCityId = id;
        form.Ref = branch;
        form.ClaimConditions = [new() { Name = "is_personal", Value = "false" }];

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Issuer).IsEqualTo("https://teamcity.example.com/app/oidc-jwt");
        await Assert.That(request.Audience).IsEqualTo("https://credible.example.com/");
        await Assert.That(request.Subject).IsEqualTo(subject);
        await Assert.That(request.ClaimConditions!.ContainsKey("branch_display_name")).IsEqualTo(hasBranch);

        var edited = FederatedCredentialForm.From(Info(request));
        await Assert.That(edited.CustomSubject).IsFalse();
        await Assert.That(edited.TeamCityIsProject).IsEqualTo(isProject);
        await Assert.That(edited.TeamCityId).IsEqualTo(id.Trim());
        await Assert.That(edited.Ref).IsEqualTo(branch);
        await Assert.That(edited.ClaimConditions.Select(c => c.Name)).IsEquivalentTo(["is_personal"]);
        await Assert.That(edited.ToRequest("client-1", null)).IsEquivalentTo(request);
    }

    [Test]
    public async Task GitLab_UsesTheServersInstance()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Provider = FederatedProvider.GitLab;
        form.ProjectPath = "group/app";
        form.IsTag = true;
        form.Ref = "v2";

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Issuer).IsEqualTo("https://gitlab.example.com");
        await Assert.That(request.Subject).IsEqualTo("project_path:group/app:ref_type:tag:ref:v2");

        var edited = FederatedCredentialForm.From(Info(request));
        await Assert.That(edited.CustomSubject).IsFalse();
        await Assert.That(edited.ProjectPath).IsEqualTo("group/app");
        await Assert.That(edited.IsTag).IsTrue();
    }

    [Test]
    [Arguments(
        "https://login.microsoftonline.com/11111111-2222-3333-4444-555555555555/v2.0",
        "/eid1/c/pub/t/dGVu/a/YXBw/sc/org-id/connection-id",
        "fb60f99c-7a34-4190-8149-302f77469936"
    )]
    [Arguments(
        "https://vstoken.dev.azure.com/0f4b5e6a-1111-2222-3333-444444444444",
        "sc://acme/Web/credible",
        "api://AzureADTokenExchange"
    )]
    public async Task AzureDevOps_TakesTheConnectionsIssuerAndSubject_WithTheIssuersAudience(
        string issuer,
        string subject,
        string audience
    )
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Provider = FederatedProvider.AzureDevOps;
        form.Issuer = $" {issuer} ";
        form.Subject = subject;

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Issuer).IsEqualTo(issuer);
        await Assert.That(request.Audience).IsEqualTo(audience);
        await Assert.That(request.Subject).IsEqualTo(subject);

        var edited = FederatedCredentialForm.From(Info(request));
        await Assert.That(edited.CustomSubject).IsFalse();
        await Assert.That(edited.EffectiveIssuer).IsEqualTo(issuer);
        await Assert.That(edited.EffectiveSubject).IsEqualTo(subject);
    }

    [Test]
    public async Task Generic_SendsTheConditions_WithoutEmptyOnes()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.Provider = FederatedProvider.Generic;
        form.Issuer = "https://ci.example.com";
        form.ClaimConditions = [new() { Name = "project", Value = "web" }, new() { Name = " ", Value = "ignored" }];

        var request = form.ToRequest("client-1", null);

        await Assert.That(request.Subject).IsNull();
        await Assert
            .That(request.ClaimConditions!)
            .IsEquivalentTo(new Dictionary<string, string> { ["project"] = "web" });
    }

    [Test]
    public async Task AWildcardSubject_IsShownAsWritten()
    {
        var form = FederatedCredentialForm.New(Settings);
        form.CustomSubject = true;
        form.Subject = "repo:acme/web:*";

        var edited = FederatedCredentialForm.From(Info(form.ToRequest("client-1", null)));

        await Assert.That(edited.CustomSubject).IsTrue();
        await Assert.That(edited.EffectiveSubject).IsEqualTo("repo:acme/web:*");
    }

    private static FederatedCredentialInfo Info(SaveFederatedCredentialRequest request) =>
        new(
            Guid.NewGuid(),
            request.Name,
            request.Provider,
            request.Issuer,
            request.Audience,
            request.Subject,
            request.ClaimConditions ?? new Dictionary<string, string>(),
            null
        );
}
